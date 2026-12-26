using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Guest;

/// <summary>A tela Entrar (SPEC-0024).</summary>
internal sealed class EntryScreen(IPage page) : GuestScreen(page)
{
    public ILocator Title => Page.GetByRole(AriaRole.Heading, new() { Name = "Você escolhe o som da noite" });

    public ILocator Comanda => Page.GetByLabel("Número da comanda", new() { Exact = true });

    public ILocator Code => Page.GetByLabel("Código da TV", new() { Exact = true }).Filter(new() { Visible = true });

    /// <summary>O que aparece no lugar do campo quando o passe veio pelo endereço.</summary>
    public ILocator PassRead => Shown("Código lido do QR Code");

    public ILocator TypeCodeButton => Button("Digitar o código");

    public ILocator EnterButton => Button("Entrar");

    /// <summary>Abre a entrada do bar. As miniaturas de todas as telas seguintes são uma imagem local.</summary>
    /// <param name="address">O endereço, com o <c>#k=</c> se veio pelo QR Code.</param>
    /// <param name="realClock">
    /// Deixa o relógio do navegador como é. Só com ele o navegador diz quando a página apareceu na tela; em troca, o teste espera
    /// de verdade, e não pode usar o que adianta o relógio.
    /// </param>
    /// <param name="until">O que esperar da página: com um arquivo dela seguro, <c>Load</c> não chega.</param>
    public async Task OpenAsync(Uri address, bool realClock = false, WaitUntilState until = WaitUntilState.Load)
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

        await Page.GotoAsync(address.ToString(), new() { WaitUntil = until });
        await Assertions.Expect(Title).ToBeVisibleAsync();
    }

    /// <summary>Lê o QR Code neste mesmo navegador: abre o endereço dele por cima da página que estiver aberta.</summary>
    public Task ReadQrCodeAsync(Uri qrCode) => Page.GotoAsync(qrCode.ToString());

    /// <summary>Segura o arquivo que lê o passe, como o sinal ruim, até esta tarefa acabar.</summary>
    public Task HoldPassScriptAsync(Task release) => Page.RouteAsync("**/js/guest/pass*", async route =>
    {
        await release;
        await route.ContinueAsync();
    });

    public async Task FillAsync(string comanda, string code)
    {
        await Comanda.FillAsync(comanda);
        await Code.FillAsync(code);
    }

    /// <summary>Toca em "Entrar" e espera a página que vier: a busca ou esta, com o erro.</summary>
    public Task EnterAsync() => SendAsync(EnterButton);

    /// <summary>Segue o link do rodapé.</summary>
    public async Task<PrivacyScreen> OpenPrivacyAsync()
    {
        await ReplacePageAsync(() => Page.GetByRole(AriaRole.Link, new() { Name = "aviso de privacidade", Exact = true }).ClickAsync());
        return new PrivacyScreen(Page);
    }
}
