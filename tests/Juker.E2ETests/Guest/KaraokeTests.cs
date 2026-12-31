using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.E2ETests.Admin;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>
/// Quem quer cantar parte do clipe, chega à versão karaokê e a pede (SPEC-0017), enquanto o bar tiver karaokê (SPEC-0055).
/// </summary>
[Trait("Category", "E2E")]
public sealed class KaraokeTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Clip = "Serenata de Ensaio (Ao Vivo)";
    private const string ClipVideo = "E2Eclipe001";
    private const string Karaoke = "Serenata de Ensaio";
    private const string KaraokeVideo = "E2Ekaraoke1";
    private const string Artist = "Banda do Ensaio";
    private const string Saved = "Ajustes salvos. Já estão valendo.";
    private const int Height = 844;

    [Fact]
    [Trait("Spec", "SPEC-0017:E2E-01")]
    public async Task Canta_a_partir_do_clipe_e_a_TV_recebe_a_versao_karaoke()
    {
        // Dado um bar com as duas versões, sem playlist da casa, e a comanda 12 dentro dele
        var ct = TestContext.Current.CancellationToken;
        var slug = RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz", 10);
        await RunAsync(["venue", "--slug", slug, "--name", $"Bar {slug}", "--comandas", "1-300"]);
        await ImportBothVersionsAsync(slug);
        var tv = await app.Control.ConnectTvAsync(slug, ct);
        var code = (await tv.SyncAsync(new TvBeat(), ct)).Code;
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var (entry, search, queue) = (new EntryScreen(page), new SearchScreen(page), new QueueScreen(page));
        await entry.OpenAsync(new Uri(app.HostUrl, $"/b/{slug}"));
        await entry.FillAsync("12", code);
        await entry.EnterAsync();

        // Quando ela busca, então vê as duas versões, e só o clipe tem "Cantar esta"
        await search.SearchAsync("serenata");
        await Expect(search.Songs).ToHaveCountAsync(2);
        await Expect(search.KaraokeMode).ToHaveAttributeAsync("aria-checked", "false");
        await Expect(search.SingButton(Clip, Artist)).ToHaveCountAsync(1);
        await Expect(search.Songs.GetByText("Cantar esta")).ToHaveCountAsync(1);
        await ShouldFitAsync(page, search);

        // Quando toca nele, então o campo tem o nome limpo, o modo está ligado e só resta a versão karaokê
        await search.SingAsync(Clip, Artist);
        await Expect(search.Field).ToHaveValueAsync(Karaoke);
        await Expect(search.KaraokeMode).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(search.Songs).ToHaveCountAsync(1);
        await Expect(search.Songs).ToContainTextAsync("Karaokê");
        await Expect(search.Songs.GetByText("Cantar esta")).ToHaveCountAsync(0);
        await ShouldFitAsync(page, search);

        // E, pedida, é ela que a TV recebe
        await search.RequestAsync(Karaoke, Artist);
        await Expect(queue.Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();
        var playing = (await tv.SyncAsync(new TvBeat(), ct)).Now;
        playing.Should().NotBeNull("a fila tem o pedido dela");
        playing.ExternalId.Should().Be(KaraokeVideo);
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:E2E-01")]
    public async Task A_equipe_desliga_o_karaoke_e_ele_some_da_busca_ate_ela_ligar_de_novo()
    {
        // Dado um bar com as duas versões, a comanda 12 em Buscar e a Ana em Ajustes, os dois no celular
        var bar = await AdminBar.CreateAsync(app);
        await ImportBothVersionsAsync(bar.Path["/b/".Length..]);
        var panel = await playwright.NewAdminPageAsync(mobile: true);
        var now = await SignInAsync(panel, bar);
        var phone = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var (entry, search) = (new EntryScreen(phone), new SearchScreen(phone));
        await entry.OpenAsync(new Uri(app.HostUrl, bar.Path));
        await entry.FillAsync("12", await now.ReadTvCodeAsync());
        await entry.EnterAsync();
        await search.SearchAsync("serenata");
        await Expect(search.Songs).ToHaveCountAsync(2);
        var settings = await now.OpenSettingsAsync();
        await Expect(settings.Title).ToBeVisibleAsync();
        await Expect(settings.Karaoke).ToBeCheckedAsync();
        (await settings.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "nada passa da largura da tela");
        (await settings.TooSmallAsync()).Should().BeEmpty();
        await playwright.AssertNoA11yViolationsAsync(panel);

        // Quando ela desmarca a caixa e salva
        await settings.Karaoke.UncheckAsync();
        await settings.SaveAsync();
        await Expect(settings.Shown(Saved)).ToBeVisibleAsync();
        await Expect(settings.Karaoke).Not.ToBeCheckedAsync();
        await playwright.AssertNoA11yViolationsAsync(panel);

        // Então a 12 abre Buscar sem o botão, e a lista que aparece enquanto ela digita só tem o clipe, sem "Cantar esta"
        await search.OpenAsync();
        await Expect(search.KaraokeMode).ToHaveCountAsync(0);
        await search.TypeAsync("serenata");
        await Expect(search.Songs).ToHaveCountAsync(1);
        await Expect(search.SongOf(Clip, Artist)).ToBeVisibleAsync();
        await Expect(search.Shown("Cantar esta")).ToHaveCountAsync(0);
        await ShouldFitAsync(phone, search);

        // E, quando ela marca de novo, a próxima busca traz as duas versões e o botão
        await settings.Karaoke.CheckAsync();
        await settings.SaveAsync();
        await Expect(settings.Shown(Saved)).ToBeVisibleAsync();
        await search.SearchAsync("serenata");
        await Expect(search.Songs).ToHaveCountAsync(2);
        await Expect(search.KaraokeMode).ToBeVisibleAsync();
        await Expect(search.SingButton(Clip, Artist)).ToBeVisibleAsync();
    }

    private async Task<NowScreen> SignInAsync(IPage page, AdminBar bar)
    {
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await signIn.EnterAsync();
        var now = new NowScreen(page);
        await Expect(now.Shown(bar.Name)).ToBeVisibleAsync();
        return now;
    }

    /// <summary>O clipe e a versão karaokê, sem playlist da casa.</summary>
    private Task ImportBothVersionsAsync(string slug) => RunAsync(
        ["import-catalog", "--file", "-", "--venue", slug],
        $"titulo;artista;tipo;youtube;duracao;casa\n{Clip};{Artist};clipe;{ClipVideo};3:00;\n{Karaoke};{Artist};karaoke;{KaraokeVideo};3:00;");

    private async Task RunAsync(string[] args, string input = "")
    {
        var result = await app.Control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "o comando {0} prepara o bar. Erros: {1}", args[0], result.Error);
    }

    /// <summary>O axe não acha nada, e o botão e o campo cabem também no celular mais estreito.</summary>
    private async Task ShouldFitAsync(IPage page, SearchScreen screen)
    {
        await playwright.AssertNoA11yViolationsAsync(page);
        foreach (var width in new[] { 320, 390 })
        {
            await page.SetViewportSizeAsync(width, Height);
            (await screen.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "a tela cabe em {0} px", width);
            (await screen.TooSmallAsync()).Should().BeEmpty("em {0} px dá para tocar em tudo", width);
        }
    }
}
