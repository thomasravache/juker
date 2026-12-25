using System.Collections.Concurrent;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Home;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Web;

[Trait("Category", "E2E")]
public sealed class HomePageTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    [Theory]
    [InlineData(BrowserKind.Chromium, 390)]
    [InlineData(BrowserKind.Chromium, 320)]
    [InlineData(BrowserKind.WebKit, 390)]
    [InlineData(BrowserKind.WebKit, 320)]
    [Trait("Spec", "SPEC-0007:E2E-01")]
    public async Task Pagina_inicial_abre_com_as_fontes_do_site_e_cabe_na_tela(BrowserKind kind, int width)
    {
        // Dado um celular desta largura, com o console e os pedidos da página anotados
        var page = await browsers.NewGuestPageAsync(kind);
        await page.SetViewportSizeAsync(width, 844);
        var problems = new ConcurrentQueue<string>();
        var requests = new ConcurrentQueue<string>();
        page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.Ordinal))
            {
                problems.Enqueue(message.Text);
            }
        };
        page.PageError += (_, error) => problems.Enqueue(error);
        page.Request += (_, request) => requests.Enqueue(request.Url);

        // Quando a página inicial abre
        var home = new HomePage(page);
        (await home.OpenAsync(app.HostUrl)).Should().Be(200);

        // Então aparecem o nome e a frase, nas duas fontes do Juker
        await Assertions.Expect(home.Name).ToBeVisibleAsync();
        await Assertions.Expect(home.Promise).ToBeVisibleAsync();
        (await home.LoadedFontsAsync()).Should().Contain(["Oswald", "Inter"]);

        // E ela cabe na largura e passa no axe
        (await home.SidewaysOverflowAsync()).Should().BeLessThanOrEqualTo(0);
        await browsers.AssertNoA11yViolationsAsync(page);

        // E nada deu errado no console, e nada foi pedido a outro endereço
        problems.Should().BeEmpty();
        requests.Should().NotBeEmpty()
            .And.OnlyContain(url => new Uri(url).Authority == app.HostUrl.Authority);
    }
}
