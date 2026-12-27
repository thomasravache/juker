using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Guest;

/// <summary>O que as quatro telas do cliente têm em comum (SPEC-0024).</summary>
internal abstract class GuestScreen(IPage page) : PageObject(page)
{
    /// <summary>Este texto, à vista.</summary>
    public ILocator Shown(string text) => Page.GetByText(text).Filter(new() { Visible = true });

    /// <summary>O botão com este nome, na página inteira ou só nesta parte dela.</summary>
    public ILocator Button(string name, ILocator? part = null) =>
        (part ?? Page.Locator("body")).GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>Quantos pixels a página passa da largura da janela.</summary>
    public Task<int> OverflowAsync() =>
        Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");

    /// <summary>Cada botão ou link da navegação à vista com menos de 44×44 px, e cada campo com letra menor que 16 px.</summary>
    public Task<string[]> TooSmallAsync() => Page.EvaluateAsync<string[]>(
        """
        () => {
          const isShown = element => element.getClientRects().length > 0 && getComputedStyle(element).visibility === 'visible';
          const targets = [...document.querySelectorAll('button, a.button, nav a')].filter(isShown)
            .map(element => ({ element, box: element.getBoundingClientRect() }))
            .filter(({ box }) => box.width < 44 || box.height < 44)
            .map(({ element, box }) => `${element.textContent.trim()}: ${box.width}×${box.height}`);
          const fields = [...document.querySelectorAll('input')].filter(isShown)
            .filter(field => parseFloat(getComputedStyle(field).fontSize) < 16)
            .map(field => `${field.name}: ${getComputedStyle(field).fontSize}`);
          return [...targets, ...fields];
        }
        """);

    /// <summary>
    /// O que esconde cada borda deste elemento sem rolar a página: a janela acaba antes ou há algo por cima, como a navegação de
    /// baixo, que é fixa. Vazio se ele está inteiro à vista.
    /// </summary>
    public static Task<string[]> HiddenBehindAsync(ILocator element) => element.EvaluateAsync<string[]>(
        """
        element => {
          const box = element.getBoundingClientRect();
          const [x, y] = [box.left + box.width / 2, box.top + box.height / 2];
          // No meio de cada borda: o canto arredondado não é do elemento.
          return [['cima', x, box.top + 2], ['baixo', x, box.bottom - 2], ['esquerda', box.left + 2, y], ['direita', box.right - 2, y]]
            .map(([edge, left, top]) => ({ edge, left, top, seen: document.elementFromPoint(left, top) }))
            .filter(({ seen }) => !element.contains(seen))
            .map(({ edge, left, top, seen }) => `${edge} em ${left},${top}: ${seen ? seen.outerHTML.slice(0, 80) : 'fora da janela'}`);
        }
        """);

    /// <summary>Faz isto, que abre outra página, e espera ela abrir.</summary>
    protected async Task ReplacePageAsync(Func<Task> action)
    {
        await Page.EvaluateAsync("() => { window.__antiga = true; }");
        await action();
        await Page.WaitForFunctionAsync("() => window.__antiga !== true && document.readyState === 'complete'");
    }

    /// <summary>Vai para a tela com este nome na navegação de baixo.</summary>
    protected Task OpenTabAsync(string name) => ReplacePageAsync(
        () => Page.GetByRole(AriaRole.Navigation).GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync());

    /// <summary>Toca num botão de formulário, um segundo depois de a página aparecer, e espera a página nova.</summary>
    protected async Task SendAsync(ILocator button)
    {
        await Page.WaitForFormsAsync();
        await ReplacePageAsync(() => button.ClickAsync());
    }

    protected ILocator Section(string name) =>
        Page.Locator("section").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true }) });
}
