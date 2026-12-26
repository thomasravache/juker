using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>Os problemas do navegador que não podem prender a TV nem gastar a fila.</summary>
[Trait("Category", "E2E")]
public sealed class ProblemTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 60_000;

    /// <summary>Um erro do endereço ou do navegador, e não do vídeo.</summary>
    private const int NoReferrer = 153;

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public async Task Som_bloqueado_com_a_musica_que_falha_nao_prende_a_TV()
    {
        // Dado o som bloqueado, uma música recusada e outra boa
        var refused = new BarSong(TvBar.Titled("Recusada"), FakePlayer.VideoId(FakeVideo.Refused));
        var good = new BarSong(TvBar.Titled("Boa"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, refused, good);
        await bar.RequestAsync(12, refused);
        var requestOfGood = await bar.RequestAsync(7, good);
        var tab = await TvTab.OpenAsync(
            await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken, FakePlayerMode.SoundBlocked);
        var (screen, player, traffic) = (tab.Screen, tab.Player, tab.Traffic);

        // Quando a recusada falha, então o Juker não começa nada, e só o botão fica na faixa
        await bar.ConnectAsync(tab.Page);
        await tab.UntilBeatAsync("nada toca, por causa do som", beat => beat is { Playing: null, State: "idle", Problem: "soundBlocked" });
        await Assertions.Expect(screen.SoundButton).ToBeFocusedAsync();
        (await screen.FixedTextsAsync()).Should().Contain(TvScreen.SoundBlocked)
            .And.NotContain([TvScreen.NowPlaying, "Clipe", TvScreen.Empty, TvScreen.EmptyInvite, TvScreen.Offline, TvScreen.NotReady]);
        (await screen.ShowsAsync(refused.Title)).Should().BeFalse();
        (await player.GetLoadsAsync()).Should().Equal(refused.VideoId);

        // Quando alguém aperta Enter, então o aviso some e a boa toca, bem antes dos 60 s da nova tentativa
        await tab.Page.Keyboard.PressAsync("Enter");
        await tab.UntilPlayingAsync(good);
        await Assertions.Expect(screen.SoundButton).ToBeHiddenAsync();
        await Assertions.Expect(screen.Text(good.Title)).ToBeVisibleAsync();
        await tab.UntilBeatAsync("a boa toca, sem problema", beat => beat is { Problem: null, State: "playing" } && beat.Playing == requestOfGood);
        (await player.GetLoadsAsync()).Should().Equal(refused.VideoId, good.VideoId);
        traffic.Statuses.Should().AllBeEquivalentTo(200);
        traffic.Pages.Should().Be(2, "a conexão e a tela");
    }

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public async Task Erro_do_endereco_vira_problema_e_a_musica_nao_se_perde()
    {
        // Dado uma música que toca
        var song = new BarSong(TvBar.Titled("Fica"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        var request = await bar.RequestAsync(12, song);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        var (screen, traffic) = (tab.Screen, tab.Traffic);
        await bar.ConnectAsync(tab.Page);
        await tab.UntilPlayingAsync(song);

        // Quando ela para e o player recusa o endereço do Juker
        await tab.Player.FailAsync(NoReferrer);

        // Então a tela avisa, e a batida leva um problema que o Juker aceita, com a música ainda sendo a atual
        await Assertions.Expect(screen.Text(TvScreen.NotReady)).ToBeVisibleAsync();
        await tab.UntilBeatAsync("a batida leva o problema", beat => beat is { Problem: "playerNotReady" } && beat.Playing == request);
        await Assertions.Expect(screen.Text(song.Title)).ToBeVisibleAsync();
        var seen = traffic.Statuses.Count;
        await Waiting.UntilAsync("mais uma resposta", () => Task.FromResult(traffic.Statuses.Count > seen));
        traffic.Statuses.Should().AllBeEquivalentTo(200);
        traffic.Beats.Should().OnlyContain(beat => beat.Failure == null && beat.State != "failed");
    }
}
