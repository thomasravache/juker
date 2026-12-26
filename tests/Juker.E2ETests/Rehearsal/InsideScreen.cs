using Juker.E2ETests.Pages.Guest;
using Microsoft.Playwright;

namespace Juker.E2ETests.Rehearsal;

/// <summary>O que o ensaio usa de Buscar e da Fila além do que <see cref="SearchScreen"/> e <see cref="QueueScreen"/> têm.</summary>
internal sealed class InsideScreen(IPage page) : GuestScreen(page)
{
    /// <summary>Os títulos de "Próximas", na ordem da tela.</summary>
    public ILocator NextTitles => Section("Próximas").GetByRole(AriaRole.Listitem).Locator(".song-title");

    /// <summary>As comandas de "Próximas", na ordem da tela.</summary>
    public async Task<IReadOnlyList<string>> ReadWaitingAsync()
    {
        var badges = await Section("Próximas").GetByRole(AriaRole.Listitem).GetByText("Comanda ").AllInnerTextsAsync();
        return [.. badges.Select(badge => badge.Trim()["Comanda ".Length..])];
    }

    /// <summary>Os pedidos de "Já passaram", o mais novo primeiro.</summary>
    public ILocator Finished => Section("Já passaram").GetByRole(AriaRole.Listitem);

    public ILocator FinishedTitles => Finished.Locator(".song-title");

    /// <summary>O pedido desta música em "Já passaram".</summary>
    public ILocator FinishedOf(string title) => Finished.Filter(new() { HasText = title });

    /// <summary>Em Buscar, pede a primeira música que ainda dá para pedir.</summary>
    public Task RequestFirstAsync() => SendAsync(Button("Pedir").First);

    public Task OpenSearchAsync() => OpenAsync("Buscar");

    public Task OpenQueueAsync() => OpenAsync("Fila");

    private Task OpenAsync(string tab) => ReplacePageAsync(
        () => Page.GetByRole(AriaRole.Navigation).GetByRole(AriaRole.Link, new() { Name = tab, Exact = true }).ClickAsync());
}
