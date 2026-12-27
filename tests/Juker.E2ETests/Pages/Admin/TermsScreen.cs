using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Admin;

/// <summary>A página "Antes de começar", dos termos de uso (SPEC-0047).</summary>
internal sealed class TermsScreen(IPage page) : PageObject(page)
{
    public ILocator Title => Page.GetByRole(AriaRole.Heading, new() { Name = "Antes de começar", Exact = true, Level = 1 });

    public ILocator Agree => Page.GetByLabel("Li e aceito em nome do bar.", new() { Exact = true });

    public ILocator AcceptButton => Page.GetByRole(AriaRole.Button, new() { Name = "Aceitar e abrir o painel", Exact = true });

    /// <summary>Este texto, à vista.</summary>
    public ILocator Shown(string text) => Page.GetByText(text).Filter(new() { Visible = true });

    /// <summary>Marca a caixa e envia.</summary>
    public async Task AcceptAsync()
    {
        await Agree.CheckAsync();
        await SubmitAsync();
    }

    /// <summary>Envia como está e espera a página nova.</summary>
    public async Task SubmitAsync()
    {
        await Page.WaitForFormsAsync();
        await Page.ReplaceAsync(() => AcceptButton.ClickAsync());
    }

    /// <summary>Quantos pixels a página passa da largura da janela.</summary>
    public Task<int> OverflowAsync() =>
        Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

    /// <summary>Cada botão, link ou caixa com rótulo à vista com menos de 44×44 px.</summary>
    public Task<string[]> TooSmallAsync() => Page.EvaluateAsync<string[]>(
        """
        () => [...document.querySelectorAll('button, a[href], input:not([type="hidden"])')]
          .filter(element => element.checkVisibility())
          .map(element => ({ element, box: (element.type === 'checkbox' ? element.closest('label') ?? element : element).getBoundingClientRect() }))
          .filter(({ box }) => box.width < 44 || box.height < 44)
          .map(({ element, box }) => `${element.name || element.textContent.trim()}: ${box.width}×${box.height}`)
        """);
}
