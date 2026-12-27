using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Guest;

/// <summary>A tela com o que uma busca fora do catálogo trouxe (SPEC-0014).</summary>
internal sealed class ExternalResultsScreen(IPage page) : GuestScreen(page)
{
    public ILocator TitleOf(string text) => Page.GetByRole(AriaRole.Heading, new() { Name = $"“{text}” no YouTube", Exact = true });

    public ILocator Songs => Page.GetByRole(AriaRole.Listitem).Filter(new() { Has = Page.Locator(".song") });

    /// <summary>Recarrega como a pessoa faria e espera a página nova.</summary>
    public Task ReloadAsync() => ReplacePageAsync(() => Page.ReloadAsync());

    /// <summary>Toca em "Pedir" nesta música e espera a página que vier.</summary>
    public Task RequestAsync(string title) => SendAsync(Button("Pedir", Songs.Filter(new() { HasText = title })));
}
