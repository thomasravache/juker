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
    public async Task Arquivo_do_player_que_fica_preso_avisa_em_15_s_e_60_s_depois_a_pagina_nova_toca()
    {
        // Dado o youtube.js preso na primeira vez, e um relógio que o teste adianta
        var song = new BarSong(TvBar.Titled("Espera"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        var request = await bar.RequestAsync(12, song);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        await tab.Page.Clock.InstallAsync();
        var asked = 0;
        await tab.Page.RouteAsync("**/js/tv/youtube*.js", async route =>
        {
            if (Interlocked.Increment(ref asked) > 1)
            {
                await route.ContinueAsync();
            }
        });
        await bar.ConnectAsync(tab.Page);
        await tab.UntilBeatAsync("a música espera o player", beat => beat.Playing == request && beat.Problem == null);
        (await tab.Screen.FixedTextsAsync()).Should().NotContain(TvScreen.NotReady);

        // Quando passam 15 s, então a tela avisa
        await tab.Page.Clock.FastForwardAsync(15_000);
        await Assertions.Expect(tab.Screen.Text(TvScreen.NotReady)).ToBeVisibleAsync();
        await tab.UntilBeatAsync("o Juker sabe", beat => beat.Problem is "playerNotReady");

        // Quando passam mais 60 s, então a página abre de novo, o arquivo chega e a mesma música toca
        await tab.Page.Clock.FastForwardAsync(60_000);
        await tab.UntilPlayingAsync(song);
        await Assertions.Expect(tab.Screen.Text(TvScreen.NotReady)).ToBeHiddenAsync();
        await tab.UntilBeatAsync("ela é a mesma", beat => beat is { State: "playing", Problem: null } && beat.Playing == request);
        (asked, tab.Traffic.Pages).Should().Be((2, 3), "a conexão, a tela e a tela de novo");
        tab.Traffic.Beats.Should().OnlyContain(beat => beat.Failure == null);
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
