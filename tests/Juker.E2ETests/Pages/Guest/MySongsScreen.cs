using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Guest;

/// <summary>A tela Minhas (SPEC-0041).</summary>
internal sealed class MySongsScreen(IPage page) : GuestScreen(page)
{
    public ILocator Title => Page.GetByRole(AriaRole.Heading, new() { Name = "Minhas músicas", Exact = true });

    public ILocator Songs => Page.GetByRole(AriaRole.Listitem).Filter(new() { Has = Page.Locator(".song") });

    /// <summary>O erro da última ação.</summary>
    public ILocator Refusal => Page.GetByRole(AriaRole.Alert);

    /// <summary>Os itens da navegação de baixo, na ordem.</summary>
    public ILocator Tabs => Page.GetByRole(AriaRole.Navigation).GetByRole(AriaRole.Link);

    /// <summary>Abre a tela pela navegação de baixo.</summary>
    public Task OpenAsync() => OpenTabAsync("Minhas");

    /// <summary>O botão desta música, pelo nome que o leitor de tela diz.</summary>
    public ILocator RequestAgainButton(string title) => Button($"Pedir de novo “{title}”");

    /// <summary>Toca em "Pedir de novo" nesta música e espera a página que vier.</summary>
    public Task RequestAgainAsync(string title) => SendAsync(RequestAgainButton(title));
}
