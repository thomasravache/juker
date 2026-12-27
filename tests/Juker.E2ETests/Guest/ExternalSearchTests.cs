using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>A comanda não acha a música no bar, procura no YouTube e pede (SPEC-0014).</summary>
[Trait("Category", "E2E")]
public sealed class ExternalSearchTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Song = "Canção de Fora Um";
    private const string Left = "Restam 4 de 5 buscas nesta noite.";

    [Fact]
    [Trait("Spec", "SPEC-0014:E2E-01")]
    public async Task Procura_no_YouTube_recarrega_sem_gastar_e_pede()
    {
        // Dado a comanda 12 dentro do bar e um texto que nenhum bar procurou: o resultado guardado vale para todos
        var bar = await GuestBar.CreateAsync(app);
        var text = RandomNumberGenerator.GetString("bcdfghjklmnpqrstvwxz", 14);
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var (entry, search, queue) = (new EntryScreen(page), new SearchScreen(page), new QueueScreen(page));
        await entry.OpenAsync(bar.Address);
        await entry.FillAsync("12", bar.Code);
        await entry.EnterAsync();

        // Quando o catálogo não tem a música e ela procura no YouTube
        await search.SearchAsync(text);
        await Expect(search.Shown($"Não achamos “{text}” no catálogo do bar.")).ToBeVisibleAsync();
        await Expect(search.SearchOutsideButton).ToBeVisibleAsync();
        await ShouldBeAccessibleAsync(page, search);
        var results = await search.SearchOutsideAsync();

        // Então os vídeos aparecem, e recarregar não gasta outra busca
        await Expect(results.TitleOf(text)).ToBeVisibleAsync();
        await Expect(results.Songs).ToHaveCountAsync(2);
        await Expect(results.Shown(Left)).ToBeVisibleAsync();
        await ShouldBeAccessibleAsync(page, results);
        await results.ReloadAsync();
        await Expect(results.TitleOf(text)).ToBeVisibleAsync();
        await Expect(results.Shown(Left)).ToBeVisibleAsync();

        // E pedir dali põe a música na fila
        await results.RequestAsync(Song);
        await Expect(queue.Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();
        await Expect(queue.Mine).ToContainTextAsync(Song);

        // E o catálogo do bar continua sem ela
        await page.GotoAsync($"{bar.Address}/buscar");
        await search.SearchAsync("canção de fora");
        await Expect(search.SearchOutsideButton).ToBeVisibleAsync();
        await Expect(search.Songs.Filter(new() { HasText = "Canção de Fora" })).ToHaveCountAsync(0);
    }

    private async Task ShouldBeAccessibleAsync(IPage page, GuestScreen screen)
    {
        await playwright.AssertNoA11yViolationsAsync(page);
        (await screen.TooSmallAsync()).Should().BeEmpty();
    }
}
