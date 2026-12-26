using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Tv;

/// <summary>A página "Conectar esta TV", em <c>/tv</c> (SPEC-0021).</summary>
internal sealed class ConnectTvPage(IPage page) : PageObject(page)
{
    public ILocator Heading => Page.GetByRole(AriaRole.Heading, new() { Name = "Conectar esta TV", Exact = true });

    /// <summary>Abre <c>/tv</c> e devolve o status HTTP da navegação.</summary>
    public async Task<int?> OpenAsync(Uri hostUrl) => (await Page.GotoAsync(new Uri(hostUrl, "/tv").ToString()))?.Status;

    /// <summary>Entra como a equipe entra: preenche os dois campos e aperta o botão.</summary>
    public async Task<TvScreen> ConnectAsync(string userName, string password)
    {
        await Page.GetByLabel("Usuário", new() { Exact = true }).FillAsync(userName);
        await Page.GetByLabel("Senha", new() { Exact = true }).FillAsync(password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Conectar", Exact = true }).ClickAsync();
        return new TvScreen(Page);
    }
}
