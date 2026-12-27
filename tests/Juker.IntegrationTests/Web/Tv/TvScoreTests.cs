using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Playback;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Juker.Web.UnitTests.Tv;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>O saldo das próximas chega à TV, e quem votou, não (SPEC-0019, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class TvScoreTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0019:IT-08")]
    public async Task As_proximas_levam_o_saldo_e_nada_diz_quem_votou()
    {
        // Dado uma música tocando e três esperando, com saldos 2, 0 e -1
        var core = TvCore.Load();
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        await host.RequestAsync(host.Rock, 12, "Tocando");
        await tv.IdleAsync();
        var loved = (await host.RequestAsync(host.Rock, 7, "Querida"))[0];
        await host.RequestAsync(host.Rock, 9, "Neutra");
        var hated = (await host.RequestAsync(host.Rock, 30, "Rejeitada"))[0];
        await VoteAsync(loved, 1, 261);
        await VoteAsync(loved, 1, 262);
        await VoteAsync(hated, -1, 263);

        // Quando a TV pergunta
        var body = (await tv.IdleAsync()).Text;

        // Então cada próxima tem só título, artista, comanda que pediu e saldo
        using var document = JsonDocument.Parse(body);
        var next = document.RootElement.GetProperty("next").EnumerateArray().ToList();
        next.Should().AllSatisfy(song =>
            song.EnumerateObject().Select(field => field.Name).Should().BeEquivalentTo("title", "artist", "comanda", "score"));
        next.Select(song => (song.GetProperty("title").GetString(), song.GetProperty("comanda").GetInt32(), song.GetProperty("score").GetInt32()))
            .Should().Equal(("Querida", 7, 2), ("Neutra", 9, 0), ("Rejeitada", 30, -1));
        body.Should().NotMatchRegex(@"\b26[123]\b", "são as comandas que votaram");

        // E a tela recebe o mesmo
        core.Tick(0);
        var view = core.Answer(0.5, body)[^1].View!;
        view.Next.Should().Equal(
            new TvAnswer.NextSong("Querida", "Artista de Querida", 7, 2),
            new TvAnswer.NextSong("Neutra", "Artista de Neutra", 9, 0),
            new TvAnswer.NextSong("Rejeitada", "Artista de Rejeitada", 30, -1));

        async Task VoteAsync(QueueItem request, int value, int comanda)
        {
            var guest = new GuestIdentity(host.Rock.Id, new DateOnly(2030, 1, 1), comanda, Guid.NewGuid());
            (await host.Queue.VoteAsync(guest, request.RequestId, value, TestContext.Current.CancellationToken)).Error.Should().BeNull();
        }
    }
}
