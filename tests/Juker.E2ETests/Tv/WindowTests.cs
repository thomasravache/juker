using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>Som bloqueado, duas janelas no mesmo computador, outra TV e player que não abre.</summary>
[Trait("Category", "E2E")]
public sealed class WindowTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 180_000;

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public async Task Enter_liga_o_som_a_janela_mais_nova_toca_e_outra_TV_desliga_esta()
    {
        // Dado um player que nunca abre, em outro navegador e outro bar: os 15 s dele correm enquanto o resto acontece
        var cancellationToken = TestContext.Current.CancellationToken;
        var closed = await OpenClosedPlayerAsync(cancellationToken);

        // Quando a TV conecta com o som bloqueado, então o botão tem o foco e Enter faz a música tocar
        var song = new BarSong(TvBar.Titled("Sozinho"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        await bar.RequestAsync(12, song);
        var first = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), cancellationToken, FakePlayerMode.SoundBlocked);
        await bar.ConnectAsync(first.Page);
        await ShouldTurnSoundOnAsync(first, song);
        (await closed.Screen.FixedTextsAsync()).Should().NotContain(TvScreen.NotReady, "os 15 s ainda não passaram");

        // Quando outra aba abre /tv, então ela toca e a primeira para tudo e avisa
        var second = await TvTab.OpenAsync(await first.Page.Context.NewPageAsync(), cancellationToken);
        await second.Page.GotoAsync(new Uri(app.HostUrl, "/tv").ToString());
        await second.UntilPlayingAsync(song);
        await ShouldBeOffAsync(first);

        // E continua assim depois de a segunda recarregar
        await ShouldKeepTheTurnAfterReloadAsync(second, first, song);
        await ShouldTellThePlayerDidNotOpenAsync(closed);

        // Quando a segunda fecha, então a primeira volta a tocar, sem pedir outro Enter
        await second.Page.CloseAsync();
        await Waiting.UntilAsync("a primeira abre /tv de novo", async () => (await first.Player.GetLoadsAsync()).Count == 2, 15, first.Describe);
        await first.UntilPlayingAsync(song);
        (await first.Screen.FixedTextsAsync()).Should().NotContain([TvScreen.OtherWindow, TvScreen.SoundBlocked]);

        // Quando outra TV conecta, então a página volta para a conexão, e a música é da nova
        var newTv = await bar.ConnectOtherTvAsync();
        await Assertions.Expect(new ConnectTvPage(first.Page).Heading).ToBeVisibleAsync(new() { Timeout = 10_000 });
        first.Traffic.Statuses[^1].Should().Be(401);
        (await newTv.SyncAsync(new TvBeat(), cancellationToken)).Now!.Title.Should().Be(song.Title);
    }

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public async Task Janela_que_toca_fecha_com_o_Juker_fora_e_a_antiga_so_volta_quando_ele_responde()
    {
        // Dado duas janelas, com a segunda tocando
        var song = new BarSong(TvBar.Titled("Sozinho"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        await bar.RequestAsync(12, song);
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), cancellationToken);
        await bar.ConnectAsync(first.Page);
        await first.UntilPlayingAsync(song);
        var second = await TvTab.OpenAsync(await first.Page.Context.NewPageAsync(), cancellationToken);
        await second.Page.GotoAsync(new Uri(app.HostUrl, "/tv").ToString());
        await second.UntilPlayingAsync(song);
        await ShouldBeOffAsync(first);

        // Quando o Juker sai do ar e a segunda fecha, então a primeira tenta voltar, e o aviso não dá lugar a uma página de erro
        var refused = 0;
        first.Page.RequestFailed += (_, request) =>
            _ = request.Url.EndsWith("/tv", StringComparison.Ordinal) ? Interlocked.Increment(ref refused) : 0;
        await first.Page.Context.SetOfflineAsync(true);
        await second.Page.CloseAsync();
        await Waiting.UntilAsync("a primeira procura o Juker duas vezes", () => Task.FromResult(Volatile.Read(ref refused) >= 2), 15);
        await ShouldBeOffAsync(first);
        first.Traffic.Pages.Should().Be(2, "a conexão e a tela");

        // Quando ele responde, então ela volta a tocar
        await first.Page.Context.SetOfflineAsync(false);
        await first.UntilPlayingAsync(song);
        (await first.Screen.FixedTextsAsync()).Should().NotContain(TvScreen.OtherWindow);
        first.Traffic.Pages.Should().Be(3);
    }

    private async Task<TvTab> OpenClosedPlayerAsync(CancellationToken cancellationToken)
    {
        var song = new BarSong(TvBar.Titled("Fechado"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        await bar.RequestAsync(5, song);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), cancellationToken, FakePlayerMode.NeverOpens);
        await bar.ConnectAsync(tab.Page);
        return tab;
    }

    private async Task ShouldTurnSoundOnAsync(TvTab tab, BarSong song)
    {
        await Assertions.Expect(tab.Screen.SoundButton).ToBeFocusedAsync();
        await browsers.AssertNoA11yViolationsAsync(tab.Page);
        (await tab.IsPlayingAsync(song)).Should().BeFalse();
        await tab.Page.Keyboard.PressAsync("Enter");
        await tab.UntilPlayingAsync(song);
        await Assertions.Expect(tab.Screen.SoundButton).ToBeHiddenAsync();
        (await tab.Player.GetLoadsAsync()).Should().Equal(song.VideoId);
    }

    private static async Task ShouldBeOffAsync(TvTab tab)
    {
        await Assertions.Expect(tab.Screen.Text(TvScreen.OtherWindow)).ToBeVisibleAsync();
        (await tab.Screen.FixedTextsAsync()).Where(text => text is not TvScreen.Credit).Should().Equal(TvScreen.OtherWindow);
        await Waiting.UntilAsync("a primeira para de tocar", async () => await tab.Player.GetStateAsync() is { IsPlaying: false });
    }

    // Tocar mais 6 s passa dos 5 s em que a primeira segura a trava antes de voltar.
    private static async Task ShouldKeepTheTurnAfterReloadAsync(TvTab second, TvTab first, BarSong song)
    {
        var (beats, pages) = (first.Traffic.Beats.Count, first.Traffic.Pages);
        await second.Page.ReloadAsync();
        await second.UntilPlayingAsync(song);
        var from = (await second.Player.GetStateAsync())!.Position;
        await Waiting.UntilAsync(
            "a segunda toca mais 6 s",
            async () => await second.Player.GetStateAsync() is { IsPlaying: true } state && state.Position >= from + 6,
            describe: () => $"Páginas da primeira: {first.Traffic.Pages}, antes {pages}. {second.Describe()}");
        await ShouldBeOffAsync(first);
        (await second.Player.GetLoadsAsync()).Should().Equal(song.VideoId, song.VideoId);
        (first.Traffic.Beats.Count, first.Traffic.Pages).Should().Be((beats, pages), "a primeira fica quieta");
    }

    // O problema nunca vai como falha da música: em failure, a rota responderia 400.
    private static async Task ShouldTellThePlayerDidNotOpenAsync(TvTab tab)
    {
        await Assertions.Expect(tab.Screen.Text(TvScreen.NotReady)).ToBeVisibleAsync(new() { Timeout = 16_000 });
        await tab.UntilBeatAsync("a batida leva o problema", beat => beat.Problem is "playerNotReady");
        var answered = tab.Traffic.Statuses.Count;
        await Waiting.UntilAsync("o Juker responde a ela", () => Task.FromResult(tab.Traffic.Statuses.Count > answered));
        tab.Traffic.Statuses.Should().AllBeEquivalentTo(200);
        tab.Traffic.Beats.Should().OnlyContain(beat => beat.Failure == null && beat.State != "failed");
        (await tab.Player.GetLoadsAsync()).Should().BeEmpty();
    }
}
