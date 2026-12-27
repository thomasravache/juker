using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Admin;

/// <summary>A tela de entrar do painel (SPEC-0023).</summary>
internal sealed class SignInScreen(IPage page) : PageObject(page)
{
    public ILocator Title => Page.GetByRole(AriaRole.Heading, new() { Name = "Painel do bar" });

    public ILocator UserName => Page.GetByLabel("Usuário", new() { Exact = true });

    public ILocator Password => Page.GetByLabel("Senha", new() { Exact = true });

    public ILocator ShowPassword => Page.GetByLabel("Mostrar senha", new() { Exact = true });

    public ILocator EnterButton => Page.GetByRole(AriaRole.Button, new() { Name = "Entrar", Exact = true });

    public ILocator Error => Page.GetByRole(AriaRole.Alert);

    /// <summary>
    /// Abre <c>/admin</c> sem sessão, que leva a esta tela. O relógio do navegador anda normalmente e o teste pode adiantá-lo; as
    /// miniaturas são uma imagem local.
    /// </summary>
    /// <param name="hostUrl">O endereço do host.</param>
    /// <param name="realClock">
    /// Deixa o relógio do navegador como é. Só com ele o navegador diz quando a página apareceu na tela; em troca, o teste espera
    /// de verdade, e não pode usar o que adianta o relógio.
    /// </param>
    public async Task OpenAsync(Uri hostUrl, bool realClock = false)
    {
        await Page.RouteAsync("https://i.ytimg.com/**", route => route.FulfillAsync(new()
        {
            ContentType = "image/svg+xml",
            Body = """<svg xmlns="http://www.w3.org/2000/svg" width="320" height="180"/>""",
        }));
        if (!realClock)
        {
            await Page.InstallClockAsync();
        }

        await Page.GotoAsync(new Uri(hostUrl, "/admin").ToString());
        await Assertions.Expect(Title).ToBeVisibleAsync();
    }

    public async Task FillAsync(string userName, string password)
    {
        await UserName.FillAsync(userName);
        await Password.FillAsync(password);
    }

    /// <summary>
    /// Envia o formulário e espera a página nova. Se ela é a dos termos de uso, que o bar ainda não aceitou, aceita: quem chama
    /// chega ao painel. A senha errada fica nesta tela.
    /// </summary>
    public async Task EnterAsync()
    {
        await SubmitAsync();
        var terms = new TermsScreen(Page);
        if (await terms.Title.IsVisibleAsync())
        {
            await terms.AcceptAsync();
        }
    }

    /// <summary>Envia o formulário e espera a página nova, seja qual for.</summary>
    public async Task SubmitAsync()
    {
        await Page.WaitForFormsAsync();
        await Page.ReplaceAsync(() => EnterButton.ClickAsync());
    }
}
