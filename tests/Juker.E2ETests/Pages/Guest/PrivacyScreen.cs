using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Guest;

/// <summary>O aviso de privacidade (SPEC-0024).</summary>
internal sealed class PrivacyScreen(IPage page) : GuestScreen(page)
{
    public ILocator Title => Page.GetByRole(AriaRole.Heading, new() { Name = "Aviso de privacidade" });

    /// <summary>Volta pelo navegador.</summary>
    public Task GoBackAsync() => Page.GoBackAsync();
}
