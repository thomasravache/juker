using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>Um script da tela que demora ou não chega do Juker, na abertura.</summary>
[Trait("Category", "E2E")]
public sealed class LateFileTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 60_000;
    private const string PlayerFile = "**/js/tv/youtube*.js";

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Musica_que_chega_antes_do_player_toca_assim_que_ele_chega()
    {
        // Dado o youtube.js que só chega depois de a primeira resposta estar na tela
        var song = new BarSong(TvBar.Titled("Cedo"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        var request = await bar.RequestAsync(12, song);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        var file = await HoldPlayerFileAsync(tab);
        await bar.ConnectAsync(tab.Page);
        await Assertions.Expect(tab.Screen.Text(song.Title)).ToBeVisibleAsync();
        (await tab.Player.GetLoadsAsync()).Should().BeEmpty();

        // Quando ele chega, então a música toca logo, e não 60 s depois, com o vigia
        file.SetResult();
        await tab.UntilPlayingAsync(song);
        await tab.UntilBeatAsync("o Juker sabe que ela toca", beat => beat is { State: "playing", Problem: null } && beat.Playing == request);
        (await tab.Player.GetLoadsAsync()).Should().Equal(song.VideoId);
    }

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public async Task Janela_que_perdeu_a_vez_antes_de_o_player_chegar_nao_toca()
    {
        // Dado uma janela que já sabe a música, mas ainda não tem o player, e outra que toma a vez
        var song = new BarSong(TvBar.Titled("Da outra"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        await bar.RequestAsync(12, song);
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), cancellationToken);
        var file = await HoldPlayerFileAsync(first);
        await bar.ConnectAsync(first.Page);
        await Assertions.Expect(first.Screen.Text(song.Title)).ToBeVisibleAsync();
        var second = await TvTab.OpenAsync(await first.Page.Context.NewPageAsync(), cancellationToken);
        await second.Page.GotoAsync(new Uri(app.HostUrl, "/tv").ToString());
        await second.UntilPlayingAsync(song);
        await Assertions.Expect(first.Screen.Text(TvScreen.OtherWindow)).ToBeVisibleAsync();

        // Quando o player chega à primeira
        var arrived = first.Page.WaitForResponseAsync(PlayerFile);
        file.SetResult();
        await arrived;

        // Então só a segunda toca: 3 s dão de sobra para o player da primeira abrir e carregar
        var from = (await second.Player.GetStateAsync())!.Position;
        await Waiting.UntilAsync(
            "a segunda toca mais 3 s", async () => await second.Player.GetStateAsync() is { IsPlaying: true } state && state.Position >= from + 3);
        (await first.Player.GetLoadsAsync()).Should().BeEmpty();
        await Assertions.Expect(first.Screen.Text(TvScreen.OtherWindow)).ToBeVisibleAsync();
    }

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Musica_tirada_antes_de_o_player_chegar_nao_toca_quando_ele_chega()
    {
        // Dado uma música que o Juker manda e depois tira, com o player ainda por chegar
        var bar = await TvBar.CreateAsync(app);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        var file = await HoldPlayerFileAsync(tab);
        var taken = Playing("Tirada");
        await tab.Traffic.AnswerAsync(taken);
        await bar.ConnectAsync(tab.Page);
        await Assertions.Expect(tab.Screen.Text("Tirada")).ToBeVisibleAsync();
        await tab.Traffic.AnswerAsync(taken with { Now = null });
        await Assertions.Expect(tab.Screen.Text(TvScreen.Empty)).ToBeVisibleAsync();

        // Quando ele chega e abre, e só depois vem outra, então ele só recebe a outra
        file.SetResult();
        await Waiting.UntilAsync("o player abre", async () => await tab.Player.GetStateAsync() is not null);
        var next = Playing("Outra");
        await tab.Traffic.AnswerAsync(next);
        await Waiting.UntilAsync("a outra toca", async () => await tab.Player.GetStateAsync() is { IsPlaying: true });
        (await tab.Player.GetLoadsAsync()).Should().Equal(next.Now!.ExternalId);
    }

    [Theory(Timeout = TimeoutMilliseconds)]
    [InlineData("api")]
    [InlineData("core")]
    [InlineData("screen")]
    [Trait("Spec", "SPEC-0021:E2E-02")]
    public async Task Script_que_nao_chega_na_abertura_e_pedido_de_novo_ate_a_TV_tocar(string file)
    {
        // Dado um dos scripts que o servidor não entrega: um 503, que o navegador não refaz sozinho, a cada pedido
        var song = new BarSong(TvBar.Titled("Volta"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        await bar.RequestAsync(12, song);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        var (isDown, asked) = (true, 0);
        await tab.Page.RouteAsync($"**/js/tv/{file}*.js", route =>
        {
            Interlocked.Increment(ref asked);
            return Volatile.Read(ref isDown) ? route.FulfillAsync(new() { Status = 503 }) : route.ContinueAsync();
        });
        await bar.ConnectAsync(tab.Page);
        await Waiting.UntilAsync($"o {file}.js é pedido", () => Task.FromResult(Volatile.Read(ref asked) > 0));
        await tab.Page.WaitForFunctionAsync("() => document.readyState === 'complete'");
        var before = Volatile.Read(ref asked);

        // Quando passam 5 s, então a página tenta de novo sozinha, ainda sem sucesso
        await Waiting.UntilAsync($"o {file}.js é pedido de novo", () => Task.FromResult(Volatile.Read(ref asked) > before), 12);

        // E, quando ele volta a ser entregue, a TV toca
        Volatile.Write(ref isDown, false);
        await tab.UntilPlayingAsync(song, 15);
        (await tab.Player.GetLoadsAsync()).Should().Equal(song.VideoId);
    }

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-02")]
    public async Task Sem_um_script_e_com_o_Juker_fora_a_TV_nao_vai_para_a_pagina_de_erro_do_navegador()
    {
        // Dado o core.js que não chega, e o Juker que sai do ar em seguida
        var song = new BarSong(TvBar.Titled("Volta"), FakePlayer.VideoId());
        var bar = await TvBar.CreateAsync(app, song);
        await bar.RequestAsync(12, song);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        var asked = 0;
        await tab.Page.RouteAsync("**/js/tv/core*.js", route =>
        {
            Interlocked.Increment(ref asked);
            return route.FulfillAsync(new() { Status = 503 });
        });
        var refused = 0;
        tab.Page.RequestFailed += (_, request) =>
            _ = request.Url.EndsWith("/tv", StringComparison.Ordinal) ? Interlocked.Increment(ref refused) : 0;
        await bar.ConnectAsync(tab.Page);
        await Waiting.UntilAsync("o core.js é pedido", () => Task.FromResult(Volatile.Read(ref asked) > 0));
        await tab.Page.Context.SetOfflineAsync(true);

        // Quando ela procura o Juker e não acha, então continua na página dela
        await Waiting.UntilAsync("a página procura o Juker", () => Task.FromResult(Volatile.Read(ref refused) > 0), 12);
        await Assertions.Expect(tab.Screen.Text(TvScreen.Credit)).ToBeVisibleAsync();

        // E, com ele de volta, ela toca
        await tab.Page.UnrouteAsync("**/js/tv/core*.js");
        await tab.Page.Context.SetOfflineAsync(false);
        await tab.UntilPlayingAsync(song, 15);
    }

    /// <summary>Prende o <c>youtube.js</c> desta aba até o teste o soltar.</summary>
    private static async Task<TaskCompletionSource> HoldPlayerFileAsync(TvTab tab)
    {
        var arrival = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await tab.Page.RouteAsync(PlayerFile, async route =>
        {
            await arrival.Task;
            await route.ContinueAsync();
        });
        return arrival;
    }

    private static TvAnswer Playing(string title) => new()
    {
        Venue = "Bar do Rock",
        Now = new TvSong(Guid.NewGuid(), "youtube", FakePlayer.VideoId(), title, "Artista", "clip", 12, 0),
        Next = [],
        Paused = false,
        Accepting = true,
        RetryIn = null,
        Code = "4821",
        Address = "juker.exemplo/b/rock",
        QrUrl = "/api/v1/tv/qr.svg?v=9f2c01ab",
        Reserve = [],
        Version = "3b1f0c77a2d94e10",
    };
}
