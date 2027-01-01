using AwesomeAssertions;
using Juker.E2ETests.Admin;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>A equipe marca o que o bar toca, e a comanda só acha e só pede o que é disso (SPEC-0057).</summary>
[Trait("Category", "E2E")]
public sealed class VenueGenresTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Artist = "Orquestra do Ensaio";
    private const int Height = 844;

    [Fact]
    [Trait("Spec", "SPEC-0057:E2E-01")]
    public async Task A_equipe_marca_Rock_e_o_samba_some_da_busca_de_quem_ja_estava_no_bar()
    {
        // Dado um bar com um rock e um samba, cada um em clipe e em karaokê, a comanda 12 em Buscar e a Ana em Ajustes, no celular
        var bar = await AdminBar.CreateAsync(app);
        await ImportAsync(bar.Path["/b/".Length..]);
        var panel = await playwright.NewAdminPageAsync(mobile: true);
        var now = await SignInAsync(panel, bar);
        var phone = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var search = await EnterAsync(phone, bar, await now.ReadTvCodeAsync());
        await search.SearchAsync("batucada");
        await Expect(search.Songs).ToHaveCountAsync(2);
        await Expect(search.VenueGenres).ToHaveCountAsync(0);
        var settings = await now.OpenSettingsAsync();
        await Expect(settings.Genres).ToHaveCountAsync(14);
        await Expect(settings.Genre("Rock")).Not.ToBeCheckedAsync();
        await ShouldFitAsync(panel, settings);

        // Quando ela marca Rock e salva
        await settings.Genre("Rock").CheckAsync();
        await settings.SaveAsync();
        await Expect(settings.Shown("Ajustes salvos. Já estão valendo.")).ToBeVisibleAsync();
        await Expect(settings.Genre("Rock")).ToBeCheckedAsync();
        await Expect(settings.Genre("Samba e pagode")).Not.ToBeCheckedAsync();
        await ShouldFitAsync(panel, settings);

        // Então a 12 abre Buscar e lê o que o bar toca, e o nome do samba não acha nada enquanto ela digita
        await search.OpenAsync();
        await Expect(search.VenueGenres).ToHaveTextAsync("Este bar toca: Rock");
        await search.TypeAsync("batucada");
        await Expect(search.Shown("Não achamos “batucada” no catálogo do bar.")).ToBeVisibleAsync();
        await Expect(search.Songs).ToHaveCountAsync(0);
        await Expect(search.VenueGenres).ToHaveTextAsync("Este bar toca: Rock");
        await playwright.AssertNoA11yViolationsAsync(phone);

        // Nem com o modo karaokê ligado
        await search.SwitchKaraokeAsync();
        await Expect(search.KaraokeMode).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(search.Shown("Ainda não temos a versão karaokê dessa música.")).ToBeVisibleAsync();
        await Expect(search.Songs).ToHaveCountAsync(0);

        // E o nome do rock acha a versão karaokê dele e, sem o modo, as duas
        await search.TypeAsync("trovoada");
        await Expect(search.Songs).ToHaveCountAsync(1);
        await Expect(search.SongOf("Trovoada de Ensaio", Artist)).ToContainTextAsync("Karaokê");
        await search.SwitchKaraokeAsync();
        await Expect(search.Songs).ToHaveCountAsync(2);
        await playwright.AssertNoA11yViolationsAsync(phone);

        // E "Pedir" põe o clipe na fila
        await search.RequestAsync("Trovoada de Ensaio (Ao Vivo)", Artist);
        await Expect(new QueueScreen(phone).Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();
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

    private async Task<SearchScreen> EnterAsync(IPage page, AdminBar bar, string code)
    {
        var entry = new EntryScreen(page);
        await entry.OpenAsync(new Uri(app.HostUrl, bar.Path));
        await entry.FillAsync("12", code);
        await entry.EnterAsync();
        return new SearchScreen(page);
    }

    private async Task ImportAsync(string slug)
    {
        string[] sheet =
        [
            "titulo;artista;tipo;youtube;duracao;casa;genero",
            $"Trovoada de Ensaio (Ao Vivo);{Artist};clipe;E2Erockclip;3:00;;rock",
            $"Trovoada de Ensaio;{Artist};karaoke;E2Erockkara;3:00;;rock",
            $"Batucada de Ensaio (Ao Vivo);{Artist};clipe;E2Esambclip;3:00;;samba",
            $"Batucada de Ensaio;{Artist};karaoke;E2Esambkara;3:00;;samba",
        ];
        var result = await app.Control.RunAdminAsync(["import-catalog", "--file", "-", "--venue", slug], string.Join('\n', sheet));
        result.ExitCode.Should().Be(0, "a importação prepara o bar. Erros: {0}", result.Error);
    }

    /// <summary>O axe não acha nada e, em cada largura, tudo cabe, dá para tocar em tudo e as caixas têm as colunas do desenho.</summary>
    private async Task ShouldFitAsync(IPage page, SettingsScreen settings)
    {
        await playwright.AssertNoA11yViolationsAsync(page);
        foreach (var (width, columns) in new[] { (768, 3), (320, 2), (390, 2) })
        {
            await page.SetViewportSizeAsync(width, Height);
            (await settings.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "a tela cabe em {0} px", width);
            (await settings.TooSmallAsync()).Should().BeEmpty("em {0} px dá para tocar em tudo", width);
            (await settings.CountGenreColumnsAsync()).Should().Be(columns, "são as colunas em {0} px", width);
        }
    }
}
