using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Home;

/// <summary>A página inicial, em <c>/</c> (SPEC-0007).</summary>
internal sealed class HomePage(IPage page) : PageObject(page)
{
    public ILocator Name => Page.GetByText("Juker", new() { Exact = true });

    public ILocator Promise => Page.GetByText("Uma música de cada comanda por rodada. Ninguém paga para passar na frente.");

    /// <summary>Abre a página e devolve o status HTTP da navegação.</summary>
    public async Task<int?> OpenAsync(Uri hostUrl)
    {
        ArgumentNullException.ThrowIfNull(hostUrl);

        var response = await Page.GotoAsync(new Uri(hostUrl, "/").ToString());
        return response?.Status;
    }

    /// <summary>As famílias de fonte que o navegador baixou e está usando.</summary>
    public Task<string[]> LoadedFontsAsync() => Page.EvaluateAsync<string[]>(
        """
        async () => {
          await document.fonts.ready;
          return [...document.fonts].filter(font => font.status === 'loaded').map(font => font.family.replace(/["']/g, ''));
        }
        """);

    /// <summary>Quantos pixels a página passa da largura da tela.</summary>
    public Task<int> SidewaysOverflowAsync() => Page.EvaluateAsync<int>(
        "() => document.documentElement.scrollWidth - document.documentElement.clientWidth");
}
