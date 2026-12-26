using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Rehearsal;

/// <summary>
/// "Jornada curta": entrar, pedir, tocar e pular, no AppHost ou, com as quatro variáveis, no pacote que vai para o bar. No pacote não
/// existe <c>/_test</c>, e nada aqui o chama (SPEC-0036, seção 6).
/// </summary>
[Trait("Category", "E2E")]
public sealed class ShortJourneyTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Requested = "Pedido da comanda 12";

    [Fact]
    [Trait("Spec", "SPEC-0036:E2E-03")]
    public async Task Entra_pede_Evidencias_ve_tocar_e_o_gerente_pula()
    {
        // Dado um bar com "Evidências" e nenhuma playlist da casa
        using var journey = new Journey();
        var song = new BarSong("Evidências", FakePlayer.VideoId()) { Artist = "Ensaio Geral" };
        var target = JourneyTarget.Read(Environment.GetEnvironmentVariable);
        var bar = target is null ? await RehearsalBar.CreateAsync(app, "gil", song) : RehearsalBar.Of(target);

        journey.Step("a TV conecta pela página");
        var tv = await BarTv.ConnectAsync(await browsers.NewTvPageAsync(), bar, journey.Token);
        await Expect(tv.Screen.Text(TvScreen.EmptyInvite)).ToBeVisibleAsync();

        journey.Step("o celular entra com o código da TV e pede");
        var phone = new Phone(await browsers.NewGuestPageAsync(BrowserKind.Chromium), "12");
        await phone.EnterAsync(bar, await tv.ReadCodeAsync());
        if (target is not null)
        {
            await ShouldHaveSafeCookieAsync(phone.Page);
        }

        await phone.Search.SearchAsync("evidencias");
        await phone.Search.RequestAsync(song.Title, song.Artist);
        await Expect(phone.Queue.NowPlaying.Or(phone.Queue.Mine).Filter(new() { HasText = song.Title })).ToBeVisibleAsync();

        journey.Step("a TV toca");
        await tv.ShouldSayAsync(song.Title, Requested);
        await Waiting.UntilAsync(
            "o vídeo toca", async () => await tv.Tab.Player.GetStateAsync() is { IsPlaying: true }, describe: tv.Tab.Describe);
        (await tv.Tab.Player.GetLoadsAsync()).Should().ContainSingle();
        await phone.Queue.WaitForNewsAsync();
        await Expect(phone.Queue.NowPlaying).ToContainTextAsync(song.Title);

        journey.Step("o gerente pula");
        var panel = await BarPanel.SignInAsync(await browsers.NewAdminPageAsync(mobile: false), bar);
        await Expect(panel.Now.NowPlaying).ToContainTextAsync("Comanda 12");
        await panel.Now.PressAsync(panel.Now.Button("Pular"));
        await Expect(tv.Screen.Text(TvScreen.Empty)).ToBeVisibleAsync(new() { Timeout = 10_000 });
        await Waiting.UntilAsync(
            "o vídeo para", async () => await tv.Tab.Player.GetStateAsync() is { IsPlaying: false }, describe: tv.Tab.Describe);
        await phone.ShouldReadAsync(song, "O bar pulou.");
    }

    /// <summary>No site em HTTPS, o cookie da sessão e o do aparelho têm o nome protegido e só andam em HTTPS.</summary>
    private static async Task ShouldHaveSafeCookieAsync(IPage page)
    {
        // Só o nome e a proteção: a falha imprime a lista, e o valor abre a sessão
        var cookies = (await page.Context.CookiesAsync()).Select(cookie => (cookie.Name, cookie.Secure)).ToList();
        cookies.Should().ContainSingle(cookie => cookie.Name == "__Host-juker-cliente");
        cookies.Should().OnlyContain(cookie => cookie.Secure && cookie.Name.StartsWith("__Host-", StringComparison.Ordinal));
    }
}
