using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O servidor sem a chave do YouTube: as tarefas diárias não mexem no catálogo (SPEC-0038).</summary>
[Trait("Category", "Integration")]
public sealed class CheckWithoutKeyTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0038:CH-01")]
    public async Task Sem_chave_o_catalogo_fica_como_estava()
    {
        // Dado um host sem chave, com duas músicas importadas e a segunda tirada do ar pela TV
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube, key: null);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet(
            "Evidências;Chitãozinho & Xororó;clipe;evidencias1;4:38;",
            "Boate Azul;Bruno & Marrone;clipe;boateAzul01;3:50;"));
        await factory.MarkUnplayableAsync((await factory.SearchByTitleAsync(rock, "Boate Azul")).MediaId);
        var start = factory.Time.GetUtcNow();

        // Quando as tarefas diárias rodam 1 e 25 dias depois, então a busca acha só a primeira
        foreach (var days in new[] { 1, 25 })
        {
            factory.Time.SetUtcNow(start.AddDays(days));
            await factory.RunDailyJobsAsync();

            (await factory.SearchTitlesAsync(rock, "Evidências")).Should().Equal("Evidências");
            (await factory.SearchAsync(rock, "Boate Azul")).Should().BeEmpty();
        }

        youtube.Requests.Should().BeEmpty();
    }
}
