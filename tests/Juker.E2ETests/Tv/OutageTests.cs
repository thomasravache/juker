using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>Vídeo que trava, Juker que não responde e player que repete o fim: a TV se vira sozinha.</summary>
[Trait("Category", "E2E")]
public sealed class OutageTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 180_000;

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-02")]
    public async Task Video_travado_volta_e_sem_o_Juker_toca_a_da_casa_ate_ele_voltar()
    {
        // Dado A, que trava aos 20 s, B, que repete o fim do anterior, e uma música da casa
        var a = new BarSong(TvBar.Titled("Trava"), FakePlayer.VideoId(FakeVideo.Stalls, seconds: 40));
        var b = new BarSong(TvBar.Titled("Repete"), FakePlayer.VideoId(FakeVideo.RepeatsEnd, seconds: 60));
        var house = new BarSong(TvBar.Titled("Anna Júlia"), FakePlayer.VideoId()) { Artist = "Los Hermanos", IsHouse = true };
        var bar = await TvBar.CreateAsync(app, a, b, house);
        var requestOfA = await bar.RequestAsync(12, a);
        var requestOfB = await bar.RequestAsync(7, b);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        var (screen, player, traffic) = (tab.Screen, tab.Player, tab.Traffic);
        await bar.ConnectAsync(tab.Page);

        // Quando A trava, então ela volta do mesmo ponto sem ninguém mexer
        await Waiting.UntilAsync("A é carregada de novo", async () => (await player.GetLoadsAsync()).Count == 2, 55, tab.Describe);
        await tab.UntilPlayingAsync(a);
        (await player.GetStateAsync())!.Position.Should().BeInRange(19, 23);
        (await screen.FixedTextsAsync()).Should().Equal(TvScreen.Credit, TvScreen.NowPlaying, "Clipe", TvScreen.UpNext, TvScreen.Invite);

        // Quando as batidas ficam presas, então a tela avisa e A vai até o fim
        await traffic.HoldAsync();
        await Assertions.Expect(screen.Text(TvScreen.Offline)).ToBeVisibleAsync(new() { Timeout = 16_000 });
        traffic.Held.Should().BeInRange(2, 3, "cada batida desiste em 5 s, e uma sai por vez");
        (await tab.IsPlayingAsync(a)).Should().BeTrue("a música não para por causa do Juker");
        await Waiting.UntilAsync("A chega ao fim", async () => await player.GetStateAsync() is { State: 0, Position: 40 }, 20, tab.Describe);

        // E depois toca a da casa, com o aviso ainda na tela
        await tab.UntilPlayingAsync(house, 15);
        await Assertions.Expect(screen.Text(house.Title)).ToBeVisibleAsync();
        await Assertions.Expect(screen.Text(house.Artist)).ToBeVisibleAsync();
        (await screen.FixedTextsAsync()).Should().Contain([TvScreen.HouseSong, TvScreen.Offline]).And.NotContain("Clipe");
        (await screen.ShowsAsync("Pedido da comanda 12")).Should().BeFalse();

        // Quando as batidas voltam a passar, então B entra e o fim repetido não a pula
        await traffic.ReleaseAsync();
        await tab.UntilPlayingAsync(b, 15);
        await tab.UntilBeatAsync("o Juker sabe que B toca", beat => beat.State is "playing" && beat.Playing == requestOfB);
        await Assertions.Expect(screen.Text(b.Title)).ToBeVisibleAsync();
        await Assertions.Expect(screen.Text(TvScreen.Offline)).ToBeHiddenAsync();
        (await screen.ShowsAsync("Pedido da comanda 7")).Should().BeTrue();
        (await player.GetLoadsAsync()).Should().Equal(a.VideoId, a.VideoId, house.VideoId, b.VideoId);

        // E a fila só soube do fim de A, uma vez só na conta dela
        traffic.Beats.Where(beat => beat.State is "ended" or "failed").Select(beat => (beat.Playing, beat.State))
            .Should().NotBeEmpty().And.AllBeEquivalentTo(((Guid?)requestOfA, "ended"));
        traffic.Statuses.Should().AllBeEquivalentTo(200);
        traffic.Pages.Should().Be(2, "a conexão e a tela: nada recarregou");
    }
}
