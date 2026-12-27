using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O limite de buscas de cada comanda por noite (SPEC-0014, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalLimitTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0014:IT-03")]
    public async Task Quarenta_buscas_ao_mesmo_tempo_dao_5_chamadas_e_35_recusas()
    {
        const int Attempts = 40;
        var ct = TestContext.Current.CancellationToken;
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando 40 aparelhos da comanda 12 buscam textos diferentes no mesmo instante
        var together = new Rendezvous(Attempts);
        var results = await Task.WhenAll(Enumerable.Range(1, Attempts).Select(number => Task.Run(
            async () =>
            {
                var guest = await factory.GuestAsync(rock, 12);
                await together.ArriveAsync(ct);
                return await factory.SearchOutsideAsync(guest, $"música {number}");
            },
            ct)));

        // Então 5 saem e 35 são recusadas com o número do bar
        var found = results.Where(result => result.IsSuccess).Select(result => result.Value).ToList();
        found.Should().HaveCount(5);
        results.Where(result => result.IsFailure).Select(result => result.Error)
            .Should().HaveCount(35).And.OnlyContain(error => error == ExternalShortcuts.LimitReached("as 5 buscas"));
        youtube.Searches.Should().HaveCount(5);
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(0);

        // E texto já guardado ainda responde, e a comanda 7 busca normalmente
        var saved = await factory.FindOutsideAsync(rock, 12, found[0].Text);
        saved.Items.Should().Equal(found[0].Items).And.NotBeEmpty();
        saved.SearchesLeft.Should().Be(0);
        (await factory.FindOutsideAsync(rock, 7, "Boate Azul")).SearchesLeft.Should().Be(4);

        // E, na noite seguinte, a 12 tem 5 de novo
        factory.Time.Advance(TimeSpan.FromDays(1));
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(5);
        (await factory.FindOutsideAsync(rock, 12, "Tempo Perdido")).SearchesLeft.Should().Be(4);
    }

    [Theory]
    [InlineData(3, "as 3 buscas")]
    [InlineData(1, "a busca")]
    [Trait("Spec", "SPEC-0014:IT-03")]
    public async Task Limite_do_bar_e_o_que_vale_e_aparece_na_recusa(int limit, string used)
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", $"{limit}");
        for (var number = 1; number <= limit; number++)
        {
            (await factory.FindOutsideAsync(rock, 12, $"música {number}")).SearchesLeft.Should().Be(limit - number);
        }

        var refused = await factory.SearchOutsideAsync(rock, 12, "mais uma");

        refused.Error.Should().Be(ExternalShortcuts.LimitReached(used));
        youtube.Searches.Should().HaveCount(limit);

        // E baixar o limite no meio da noite não deixa a conta negativa; subir devolve só a diferença
        await factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", $"{limit + 2}");
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(2);
        await factory.FindOutsideAsync(rock, 12, "mais uma");
        await factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", $"{limit}");
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(0);
    }
}
