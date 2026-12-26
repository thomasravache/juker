using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>A equipe conecta a TV e ninguém mexe mais nela.</summary>
[Trait("Category", "E2E")]
public sealed class NormalNightTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 120_000;
    private const double FullHeight = 1080;

    private static readonly string[] SongWithNext =
        [TvScreen.Credit, TvScreen.NowPlaying, "Clipe", TvScreen.UpNext, TvScreen.Invite];

    // A de 12 s, com um título que não cabe em duas linhas, B recusado, C com HTML no título e D, que só espera.
    private readonly BarSong _a = new(TvBar.Titled(LongTitle), FakePlayer.VideoId(seconds: 12)) { Artist = "Chitãozinho & Xororó" };
    private readonly BarSong _b = new(TvBar.Titled("Tempo Perdido"), FakePlayer.VideoId(FakeVideo.Refused)) { Artist = "Legião Urbana" };
    private readonly BarSong _c = new(TvBar.Titled("<b>Evidências</b><script>"), FakePlayer.VideoId()) { Artist = "<i>Artista</i>" };
    private readonly BarSong _d = new(TvBar.Titled(LongTitle), FakePlayer.VideoId());

    private static string LongTitle => string.Concat(Enumerable.Repeat("Canção de Nome Comprido Demais ", 6)).TrimEnd();

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0021:E2E-01")]
    public async Task TV_conectada_pelo_formulario_passa_a_noite_sozinha_e_se_le_de_longe()
    {
        var bar = await TvBar.CreateAsync(app, _a, _b, _c, _d);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        await tab.Page.AddInitScriptAsync(WakeLockScripts.Watch);

        // Quando a equipe conecta a TV pelo formulário, então a fila vazia convida, com o player escondido
        await ConnectAsync(tab, bar);
        await ShouldBeEmptyAsync(tab, bar);

        // Quando as comandas pedem, então A toca, com quem pediu e o que vem depois, e se lê de longe nas duas medidas
        await bar.RequestAsync(12, _a);
        await bar.RequestAsync(7, _b);
        await bar.RequestAsync(30, _c);
        await bar.RequestAsync(41, _d);
        await ShouldPlayAsync(tab, bar);

        // Quando A acaba, então B é recusado e a TV passa sozinha para C, com o título escrito letra por letra
        await Waiting.UntilAsync("C está na faixa", () => tab.Screen.ShowsAsync("Pedido da comanda 30"), 25, tab.Describe);
        await tab.UntilPlayingAsync(_c);
        (await tab.Player.GetLoadsAsync()).Should().Equal(_a.VideoId, _b.VideoId, _c.VideoId);
        (await tab.Screen.SeenAsync()).Should().Contain([_c.Title, _c.Artist, _d.Title, "Comanda 41"]).And.NotContain([_a.Title, _b.Title]);
        (await tab.Screen.FixedTextsAsync()).Should().Equal(SongWithNext);

        // E a tela fica acesa, e a noite não deixou erro, recarga nem rastro
        await ShouldStayAwakeAsync(tab.Page);
        await ShouldBeCleanAsync(tab);
    }

    private async Task ConnectAsync(TvTab tab, TvBar bar)
    {
        var connect = new ConnectTvPage(tab.Page);
        (await connect.OpenAsync(app.HostUrl)).Should().Be(200);
        await Assertions.Expect(connect.Heading).ToBeVisibleAsync();
        await browsers.AssertNoA11yViolationsAsync(tab.Page);
        tab.Traffic.Outside.Should().BeEmpty("a conexão não abre o player");
        await bar.ConnectAsync(connect);
    }

    private async Task ShouldBeEmptyAsync(TvTab tab, TvBar bar)
    {
        await Assertions.Expect(tab.Screen.Text(TvScreen.EmptyInvite)).ToBeVisibleAsync();
        (await tab.Screen.FixedTextsAsync()).Should().Equal(TvScreen.Credit, TvScreen.Empty, TvScreen.EmptyInvite);
        await ShouldInviteAsync(tab.Screen, bar, qrSize: 480, scale: 1);
        await Assertions.Expect(tab.Screen.Video).ToBeHiddenAsync();
        await browsers.AssertNoA11yViolationsAsync(tab.Page);
    }

    private async Task ShouldPlayAsync(TvTab tab, TvBar bar)
    {
        await Assertions.Expect(tab.Screen.Text(_a.Title)).ToBeVisibleAsync();
        await Assertions.Expect(tab.Screen.Text(_d.Title)).ToBeVisibleAsync();
        (await tab.Screen.FixedTextsAsync()).Should().Equal(SongWithNext);
        (await tab.Screen.SeenAsync()).Should().Contain(
            [bar.Name, "Pedido da comanda 12", _a.Artist, _b.Title, _b.Artist, "Comanda 7", _c.Title, _c.Artist, "Comanda 30", "Comanda 41"]);

        foreach (var (width, height) in new[] { (1280, 720), (1920, 1080) })
        {
            await tab.Page.SetViewportSizeAsync(width, height);
            await ShouldBeReadableAsync(tab.Screen, bar, height / FullHeight);
        }

        await browsers.AssertNoA11yViolationsAsync(tab.Page);

        // E o player abriu como manda a seção 6, com som e volume
        (await tab.Screen.PlayerOptionsAsync()).Should().Contain(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["controls"] = "0",
            ["disablekb"] = "1",
            ["fs"] = "0",
            ["rel"] = "0",
            ["playsinline"] = "1",
            ["origin"] = app.HostUrl.GetLeftPart(UriPartial.Authority),
        });
        (await tab.Player.GetStateAsync()).Should().BeEquivalentTo(new { _a.VideoId, State = 1, Muted = false, Volume = 100 });
    }

    private async Task ShouldBeReadableAsync(TvScreen screen, TvBar bar, double scale)
    {
        var video = await screen.ReadVideoAsync();
        video.WidthShare.Should().BeGreaterThanOrEqualTo(0.7);
        video.IsInside.Should().BeTrue("o vídeo cabe na tela");
        video.CoveredBy.Should().BeEmpty("nada aparece por cima do vídeo");
        await ShouldInviteAsync(screen, bar, qrSize: 320, scale);

        var texts = await screen.ReadTextsAsync();
        texts.Where(text => text.FontSize < (28 * scale) - 0.1).Should().BeEmpty("todo texto tem 28 px ou mais em 1080 linhas");
        texts.Where(text => !text.IsInside).Should().BeEmpty("nada sai da tela");
        foreach (var song in new[] { _a, _b, _c, _d })
        {
            var title = await screen.ReadTitleAsync(song.Title);
            title.FontSize.Should().BeGreaterThanOrEqualTo((40 * scale) - 0.1, "{0} é um título", song.Title);
            title.Lines.Should().BeLessThan(2.5, "{0} fica em até duas linhas", song.Title);
            (title.IsCut && !title.HasEllipsis).Should().BeFalse("o corte de {0} tem reticências", song.Title);
        }

        (await screen.ReadTitleAsync(_a.Title)).IsCut.Should().BeTrue("o título de A não cabe em duas linhas");
    }

    // O endereço, o código de 4 números e o QR Code, inteiros e do tamanho certo.
    private static async Task ShouldInviteAsync(TvScreen screen, TvBar bar, double qrSize, double scale)
    {
        var seen = await screen.SeenAsync();
        seen.Should().Contain(bar.Address);
        seen.Should().ContainSingle(text => IsCode(text));
        await Assertions.Expect(screen.QrCode).ToHaveCountAsync(1);
        (await screen.QrCode.EvaluateAsync<bool>("image => image.decode().then(() => image.naturalWidth > 0)")).Should().BeTrue();
        var box = (await screen.QrCode.BoundingBoxAsync())!;
        Math.Min(box.Width, box.Height).Should().BeGreaterThanOrEqualTo((float)((qrSize * scale) - 0.5));
        box.Y.Should().BeGreaterThanOrEqualTo(0);
        (box.Y + box.Height).Should().BeLessThanOrEqualTo((float)(FullHeight * scale));
    }

    private static bool IsCode(string text) =>
        text.Length == 11 && text.StartsWith("Código ", StringComparison.Ordinal) && text[7..].All(char.IsAsciiDigit);

    private static async Task ShouldStayAwakeAsync(IPage page)
    {
        var asked = await page.EvaluateAsync<string[]>("() => wakeLocks.map(lock => lock.type)");
        asked.Should().NotBeEmpty().And.AllBe("screen");
        await page.EvaluateAsync(WakeLockScripts.HideAndShow);
        await Waiting.UntilAsync(
            "a tela é mantida acesa de novo", async () => await page.EvaluateAsync<int>("() => wakeLocks.length") > asked.Length);
    }

    private static async Task ShouldBeCleanAsync(TvTab tab)
    {
        tab.Traffic.Pages.Should().Be(2, "a conexão e a tela");
        tab.Traffic.Problems.Should().BeEmpty();
        tab.Traffic.Statuses.Should().AllBeEquivalentTo(200);
        tab.Traffic.Outside.Should().NotBeEmpty().And.OnlyContain(url => url.StartsWith("https://www.youtube.com/", StringComparison.Ordinal));

        // O navegador não guarda nada além do cookie da TV
        (await tab.Page.Context.CookiesAsync()).Select(cookie => cookie.Name).Should().Equal("juker-tv");
        (await tab.Page.EvaluateAsync<int>("() => localStorage.length + sessionStorage.length")).Should().Be(0);
    }
}
