using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.Playback;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Juker.Web.UnitTests.Tv;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>O <c>core.js</c> e a rota da batida falam a mesma língua.</summary>
[Trait("Category", "Integration")]
public sealed class TvPageTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0045:IT-01")]
    public async Task A_TV_toca_a_primeira_passa_pela_recusada_e_segue_com_a_terceira()
    {
        // Dado A de 12 s, B recusada e C na fila
        var core = TvCore.Load();
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var a = (await host.RequestAsync(host.Rock, 12, "A"))[0];
        var b = (await host.RequestAsync(host.Rock, 7, "B"))[0];
        var c = (await host.RequestAsync(host.Rock, 30, "C"))[0];
        var page = new TvPage(host, tv, core, [VideoOf(a) with { Seconds = 12 }, VideoOf(b) with { Error = "unavailable" }, VideoOf(c)]);

        // Quando a página fica 40 s aberta, então cada uma carrega uma vez, nessa ordem
        await page.PlayAsync(40);
        page.Moves.Should().Equal($"load {a.Media.ExternalId} 0", $"load {b.Media.ExternalId} 0", $"load {c.Media.ExternalId} 0");

        // E a fila sabe o que houve com cada uma
        host.Queue.Finished.Should().Equal((a.RequestId, FinishReason.Played), (b.RequestId, FinishReason.Failed));
        (await host.NowAsync(host.Rock))!.RequestId.Should().Be(c.RequestId);
        page.LastBody!.Playing.Should().Be(c.RequestId.ToString());

        // E a tela mostra C e o convite que veio na resposta
        var view = page.Views[^1];
        view.Choice.Should().Be("song - open");
        view.Song.Should().Be(new TvView.Current { Title = "C", Artist = "Artista de C", Kind = "clip", Comanda = 30 });
        var reply = page.LastReply!;
        (view.Venue, view.Code, view.Address, view.QrUrl).Should().Be((reply.Venue, reply.Code, reply.Address, reply.QrUrl));
        view.Code.Should().Be((await host.Sessions.GetPinAsync(host.Rock.Id, TestContext.Current.CancellationToken)).Code);
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:IT-02")]
    public async Task Freio_pagina_recarregada_e_pausa_do_bar()
    {
        // Dado três pedidos recusados e uma playlist da casa
        var core = TvCore.Load();
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var refused = await host.RequestAsync(host.Rock, 12, "X", "Y", "Z");
        var house = host.SetHousePlaylist(host.Rock, "Casa")[0];
        TvSong[] videos = [.. refused.Select(item => VideoOf(item) with { Error = "unavailable" }), new TvSong("Casa") { VideoId = house.ExternalId }];
        var first = new TvPage(host, tv, core, videos);

        // Quando os três falham, então a tela espera, com a conta caindo de 30
        await first.PlayUntilAsync("a terceira falha", () => host.Queue.Finished.Count == 3, seconds: 20);
        var failedAt = first.Now;
        var before = first.Views.Count;
        await first.PlayUntilAsync("a da casa carregar", () => string.Equals(first.Moves[^1], $"load {house.ExternalId} 0", StringComparison.Ordinal), seconds: 40);
        var waiting = first.Views.Skip(before).SkipLast(1).ToList();
        waiting.Should().AllSatisfy(view => view.Choice.Should().Be("waiting retry open"));
        waiting.Select(view => view.RetryIn!.Value).Should().Equal(Enumerable.Range(1, 30).Reverse());

        // E a da casa carrega 30 s depois da terceira falha, contando a batida que a traz
        (first.Now - failedAt).Should().BeInRange(30, 32.5);

        // Quando a página recarrega com ela em 0:40, então ela volta no ponto da última batida
        await first.PlayUntilAsync("a da casa chegar a 0:40", () => first.Player.Position >= 40, seconds: 45);
        var position = first.LastBody!.Position;
        position.Should().BeInRange(37, 40);
        var second = new TvPage(host, tv, core.Renew(), videos);
        await second.PlayAsync(5);
        second.Moves.Should().Equal(string.Create(CultureInfo.InvariantCulture, $"load {house.ExternalId} {position}"));

        // Quando o bar pausa e depois continua, então o player obedece
        await host.SetPausedAsync(host.Rock, paused: true);
        await second.PlayAsync(5);
        second.Moves.Skip(1).Should().Equal("pause");
        second.Views[^1].Choice.Should().Be("song paused open");
        await host.SetPausedAsync(host.Rock, paused: false);
        await second.PlayAsync(5);
        second.Moves.Skip(1).Should().Equal("pause", "play");
    }

    private static TvSong VideoOf(QueueItem item) => new(item.Media.Title) { VideoId = item.Media.ExternalId };
}
