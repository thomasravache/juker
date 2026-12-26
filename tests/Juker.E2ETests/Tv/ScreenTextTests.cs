using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>Cada linha da tabela da tela conectada, com o servidor respondendo o que o teste escreve.</summary>
[Trait("Category", "E2E")]
public sealed class ScreenTextTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 90_000;
    private const string Venue = "Bar do <i>Rock</i>";
    private const string Code = "Código 4821";
    private const string Address = "juker.exemplo/b/rock";

    // Só o relógio que a página lê salta; as chamadas e os temporizadores seguem no tempo real.
    private const string JumpingClock =
        """
        const now = performance.now.bind(performance);
        window.jump = 0;
        performance.now = () => now() + jump * 1000;
        """;

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Com_musica_a_tela_mostra_so_o_que_a_resposta_manda()
    {
        // Dado a tela sem nenhuma resposta ainda, então ela fica escura: nenhum aviso, convite ou música
        var tab = await ConnectAsync(TestContext.Current.CancellationToken);
        (await tab.Screen.FixedTextsAsync()).Should().Equal(TvScreen.Credit);
        await ShouldNotInviteAsync(tab.Screen, hasAddress: false);

        // Quando o Juker passa a responder, então cada resposta mostra só o que é dela
        TvNextSong[] next = [new("Primeira", "Artista 1", 7), new("Segunda", "Artista 2", 30), new("Terceira", "Artista 3", 41)];
        await ShouldShowAsync(
            tab,
            Song("clip", comanda: 12) with { Next = next },
            [TvScreen.Credit, TvScreen.NowPlaying, "Clipe", TvScreen.UpNext, TvScreen.Invite],
            [Venue, "Título clip", "Artista clip", "Pedido da comanda 12", "Primeira", "Artista 1", "Comanda 7", "Comanda 30", "Comanda 41", Code, Address]);

        await ShouldShowAsync(
            tab,
            Song("karaoke", comanda: null) with { Paused = true },
            [TvScreen.Credit, TvScreen.NowPlaying, "Karaokê", TvScreen.HouseSong, TvScreen.Invite, TvScreen.Paused],
            ["Título karaoke", Code, Address]);
        (await tab.Screen.SeenAsync()).Should().NotContain(["Primeira", "Segunda", "Terceira", "Comanda 7"], "não há próximas");

        await ShouldShowAsync(
            tab,
            Song("lyric", comanda: 3) with { Accepting = false },
            [TvScreen.Credit, TvScreen.NowPlaying, "Letra", TvScreen.Closed],
            ["Título lyric", "Pedido da comanda 3"]);
        await ShouldNotInviteAsync(tab.Screen, hasAddress: false);

        await ShouldShowAsync(
            tab, Song("live", comanda: 4), [TvScreen.Credit, TvScreen.NowPlaying, "Ao vivo", TvScreen.Invite], ["Título live", Code]);
        await ShouldShowAsync(
            tab, Song("other", comanda: 5), [TvScreen.Credit, TvScreen.NowPlaying, TvScreen.Invite], ["Título other", Code]);

        // Quando o Juker se cala por 15 min, então o código velho sai da tela e o endereço fica
        await GoSilentAsync(tab);
        await ShouldNotInviteAsync(tab.Screen, hasAddress: true);
        tab.Traffic.Problems.Should().BeEmpty();
    }

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Sem_musica_a_tela_convida_ou_conta_os_segundos_da_nova_tentativa()
    {
        // Dado uma música que toca
        var tab = await ConnectAsync(TestContext.Current.CancellationToken);
        var playing = Song("clip", comanda: 12);
        string[] song = [TvScreen.Credit, TvScreen.NowPlaying, "Clipe", TvScreen.Invite];
        await ShouldShowAsync(tab, playing, song, [Code]);

        // Quando não há mais o que tocar, então a fila vazia convida; com os pedidos pausados, nem isso
        var nothing = playing with { Now = null };
        await ShouldShowAsync(tab, nothing, [TvScreen.Credit, TvScreen.Empty, TvScreen.EmptyInvite], [Code, Address]);
        await Assertions.Expect(tab.Screen.QrCode).ToHaveCountAsync(1);
        await Assertions.Expect(tab.Screen.Video).ToBeHiddenAsync();
        await ShouldShowAsync(tab, nothing with { Accepting = false }, [TvScreen.Credit, TvScreen.Empty], [Venue]);
        await ShouldNotInviteAsync(tab.Screen, hasAddress: false);

        // Quando o freio espera, então a faixa conta os segundos, sem fila vazia e sem vídeo
        await AnswerAsync(tab, nothing with { RetryIn = 25 });
        await Waiting.UntilAsync("a contagem aparece", async () => (await RetriesAsync(tab.Screen)).Count > 0);
        (await RetriesAsync(tab.Screen)).Should().ContainSingle().Which.Should().BeOneOf(Retry(25), Retry(24));
        (await tab.Screen.FixedTextsAsync()).Should().NotContain([TvScreen.Empty, TvScreen.EmptyInvite, TvScreen.NowPlaying]);
        await Assertions.Expect(tab.Screen.Video).ToBeHiddenAsync();

        // E a música que vem tira tudo isso
        await ShouldShowAsync(tab, Song("clip", comanda: 6), song, ["Pedido da comanda 6"]);
        (await RetriesAsync(tab.Screen)).Should().BeEmpty();

        // Quando a fila fica vazia e o Juker se cala por 15 min, então ela manda falar com a equipe, sem apontar a câmera para nada
        await ShouldShowAsync(tab, nothing, [TvScreen.Credit, TvScreen.Empty, TvScreen.EmptyInvite], [Code, Address]);
        await GoSilentAsync(tab);
        (await tab.Screen.FixedTextsAsync()).Should().Contain(TvScreen.Empty).And.NotContain([TvScreen.EmptyInvite, TvScreen.Invite]);
        await ShouldNotInviteAsync(tab.Screen, hasAddress: true);
        tab.Traffic.Problems.Should().BeEmpty();
    }

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task Titulos_e_artistas_longos_nao_escondem_a_comanda_nem_o_convite_e_o_QR_Code_que_falhou_volta()
    {
        // Dado um QR Code que falha na primeira vez, e três próximas com tudo comprido
        var tab = await ConnectAsync(TestContext.Current.CancellationToken);
        var requests = 0;
        await tab.Page.RouteAsync(
            "**/api/v1/tv/qr.svg*", route => Interlocked.Increment(ref requests) == 1 ? route.AbortAsync() : route.ContinueAsync());
        var title = string.Concat(Enumerable.Repeat("Canção de Nome Comprido Demais ", 6)).TrimEnd();
        var artist = string.Concat(Enumerable.Repeat("Orquestra e Coral dos Amigos do Bairro ", 4)).TrimEnd();
        TvNextSong[] next = [new($"1 {title}", $"1 {artist}", 107), new($"2 {title}", new string('W', 90), 230), new($"3 {title}", $"3 {artist}", 300)];
        await ShouldShowAsync(
            tab,
            Song("clip", comanda: 12) with { Next = next },
            [TvScreen.Credit, TvScreen.NowPlaying, "Clipe", TvScreen.UpNext, TvScreen.Invite],
            [.. next.Select(song => song.Title)]);

        // Então cada comanda aparece inteira, e o convite também, nas duas medidas
        foreach (var (width, height) in new[] { (1920, 1080), (1280, 720) })
        {
            await tab.Page.SetViewportSizeAsync(width, height);
            ILocator[] whole =
            [
                .. next.Select(song => tab.Screen.Text($"Comanda {song.Comanda}")), tab.Screen.QrCode, tab.Screen.Text(Code), tab.Screen.Text(Address),
            ];
            foreach (var one in whole)
            {
                await Assertions.Expect(one).ToBeInViewportAsync(new() { Ratio = 1 });
            }
        }

        // E o desenho que falhou é pedido de novo, sem ninguém mexer
        await Waiting.UntilAsync(
            "o QR Code aparece", () => tab.Screen.QrCode.EvaluateAsync<bool>("image => image.complete && image.naturalWidth > 0"));
        requests.Should().Be(2, "o primeiro falhou");
    }

    // Conectada, com a primeira batida presa.
    private async Task<TvTab> ConnectAsync(CancellationToken cancellationToken)
    {
        var bar = await TvBar.CreateAsync(app);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), cancellationToken);
        await tab.Page.AddInitScriptAsync(JumpingClock);
        await tab.Traffic.HoldAsync();
        await bar.ConnectAsync(tab.Page);
        await Waiting.UntilAsync("a primeira batida sai", () => Task.FromResult(tab.Traffic.Held > 0));
        return tab;
    }

    // O Juker para de responder, e passam 15 min.
    private static async Task GoSilentAsync(TvTab tab)
    {
        await tab.Traffic.HoldAsync();
        await Waiting.UntilAsync("uma batida fica presa", () => Task.FromResult(tab.Traffic.Held > 0));
        await JumpAsync(tab, 15 * 60);
        await Waiting.UntilAsync("o convite manda falar com a equipe", () => tab.Screen.ShowsAsync(TvScreen.AskStaff));
    }

    private static async Task JumpAsync(TvTab tab, int seconds) => await tab.Page.EvaluateAsync("seconds => { jump += seconds; }", seconds);

    // 2 s a mais no relógio da página fazem a batida sair na hora.
    private static async Task AnswerAsync(TvTab tab, TvAnswer answer)
    {
        await tab.Traffic.AnswerAsync(answer);
        await JumpAsync(tab, 2);
    }

    /// <summary>Com esta resposta, dos textos fixos só estes estão à vista, e estes outros também.</summary>
    private static async Task ShouldShowAsync(TvTab tab, TvAnswer answer, string[] texts, string[] others)
    {
        await AnswerAsync(tab, answer);
        IReadOnlyList<string> seen = [];
        await Waiting.UntilAsync(
            string.Join(", ", texts),
            async () => (seen = await tab.Screen.FixedTextsAsync()).SequenceEqual(texts, StringComparer.Ordinal),
            describe: () => $"À vista: {string.Join(", ", seen)}.");
        (await tab.Screen.SeenAsync()).Should().Contain(others);
    }

    private static async Task ShouldNotInviteAsync(TvScreen screen, bool hasAddress)
    {
        await Assertions.Expect(screen.QrCode).ToHaveCountAsync(0);
        var seen = await screen.SeenAsync();
        seen.Should().NotContain(text => text.StartsWith("Código", StringComparison.Ordinal));
        seen.Contains(Address).Should().Be(hasAddress);
    }

    private static string Retry(int seconds) => $"O vídeo não tocou. Tentando de novo em {seconds} s…";

    private static async Task<IReadOnlyList<string>> RetriesAsync(TvScreen screen) =>
        [.. (await screen.SeenAsync()).Where(text =>
            text.StartsWith("O vídeo não tocou. Tentando de novo em ", StringComparison.Ordinal) && text.EndsWith(" s…", StringComparison.Ordinal))];

    private static TvAnswer Song(string kind, int? comanda) => new()
    {
        Venue = Venue,
        Now = new TvSong(Guid.NewGuid(), "youtube", FakePlayer.VideoId(), $"Título {kind}", $"Artista {kind}", kind, comanda, 0),
        Next = [],
        Paused = false,
        Accepting = true,
        RetryIn = null,
        Code = "4821",
        Address = Address,
        QrUrl = "/api/v1/tv/qr.svg?v=9f2c01ab",
        Reserve = [],
        Version = "3b1f0c77a2d94e10",
    };
}
