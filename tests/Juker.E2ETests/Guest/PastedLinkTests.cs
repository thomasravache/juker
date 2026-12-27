using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>A comanda já tem o link no celular, cola em Buscar e a música entra na fila (SPEC-0046).</summary>
[Trait("Category", "E2E")]
public sealed class PastedLinkTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Wrong = "https://vimeo.com/1";
    private const string Invalid = "Esse link não é de um vídeo do YouTube.";

    [Fact]
    [Trait("Spec", "SPEC-0046:E2E-01")]
    public async Task Cola_um_link_errado_ve_por_que_e_com_o_certo_a_musica_entra_na_fila()
    {
        // Dado a comanda 12 dentro do bar, num celular pequeno e com uma lista comprida antes do campo
        var bar = await GuestBar.CreateAsync(app, moreSuggestions: 15);
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var (width, height) = (page.ViewportSize!.Width, page.ViewportSize.Height);
        await page.SetViewportSizeAsync(320, 568);
        var (entry, search, queue) = (new EntryScreen(page), new SearchScreen(page), new QueueScreen(page));
        await entry.OpenAsync(bar.Address);
        await entry.FillAsync("12", bar.Code);
        await entry.EnterAsync();
        await Expect(search.LinkField).ToBeVisibleAsync();
        await Expect(search.LinkField).Not.ToBeInViewportAsync();

        // Quando cola um link de outro site, então vê o erro, ligado ao campo, que ainda tem o link
        await search.RequestByLinkAsync(Wrong);
        await Expect(search.Shown(Invalid)).ToBeVisibleAsync();
        await Expect(search.LinkField).ToHaveValueAsync(Wrong);
        await Expect(search.LinkField).ToHaveAccessibleDescriptionAsync(Invalid);

        // E a página já abre no campo, com ele e o erro à vista
        await Expect(search.LinkField).ToBeFocusedAsync();
        (await GuestScreen.HiddenBehindAsync(search.LinkField)).Should().BeEmpty();
        (await GuestScreen.HiddenBehindAsync(search.Shown(Invalid))).Should().BeEmpty();
        (await search.OverflowAsync()).Should().Be(0);
        await page.SetViewportSizeAsync(width, height);
        await playwright.AssertNoA11yViolationsAsync(page);
        (await search.TooSmallAsync()).Should().BeEmpty();
        (await search.OverflowAsync()).Should().Be(0);

        // Quando cola o do YouTube, então a música entra na fila
        await search.RequestByLinkAsync("https://youtu.be/E2Evideo003?si=x");
        await Expect(queue.Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();
        await Expect(queue.Mine).ToContainTextAsync("Canção de Fora Três");
    }
}
