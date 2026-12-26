using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.E2ETests.Tv;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Rehearsal;

/// <summary>O celular de um cliente, do começo ao fim da noite.</summary>
internal sealed class Phone(IPage page, string comanda)
{
    private const string NotReloaded = "() => window.__desdeAntesDaQueda === true";

    public EntryScreen Entry { get; } = new(page);

    public SearchScreen Search { get; } = new(page);

    public QueueScreen Queue { get; } = new(page);

    public InsideScreen Inside { get; } = new(page);

    public IPage Page => page;

    /// <summary>Abre a entrada do bar e entra com o código da TV.</summary>
    public async Task EnterAsync(RehearsalBar bar, string code)
    {
        await Entry.OpenAsync(bar.Address);
        await EnterAgainAsync(code);
    }

    /// <summary>Entra pela tela Entrar, que já está aberta, e chega a Buscar.</summary>
    public async Task EnterAgainAsync(string code)
    {
        await Entry.FillAsync(comanda, code);
        await Entry.EnterAsync();
        await Expect(Search.Field).ToBeVisibleAsync();
    }

    /// <summary>Procura a música pelo título e toca em "Pedir".</summary>
    public async Task RequestAsync(BarSong song)
    {
        await Inside.OpenSearchAsync();
        await Search.SearchAsync(song.Title);
        await Search.RequestAsync(song.Title, song.Artist);
    }

    /// <summary>Pede e confere o lugar que a Fila mostra.</summary>
    public async Task RequestAsync(BarSong song, int position)
    {
        await RequestAsync(song);
        await Expect(Queue.Shown($"Pedido feito! É a {position}ª da fila.")).ToBeVisibleAsync();
    }

    /// <summary>A busca por esta música, em Buscar, não traz nada.</summary>
    public async Task ShouldNotFindAsync(BarSong song)
    {
        await Inside.OpenSearchAsync();
        await Search.SearchAsync(song.Title);
        await Expect(Search.Shown($"Não achamos “{song.Title}” no catálogo do bar.")).ToBeVisibleAsync();
        await Expect(Search.Songs).ToHaveCountAsync(0);
    }

    /// <summary>Em "Já passaram", o pedido desta música acabou assim.</summary>
    public async Task ShouldReadAsync(BarSong song, string ending)
    {
        await Queue.WaitForNewsAsync();
        await Expect(Inside.FinishedOf(song.Title)).ToContainTextAsync(ending);
    }

    /// <summary>"Próximas" tem estas músicas, nesta ordem, e mais nenhuma.</summary>
    public Task ShouldListNextAsync(params BarSong[] songs) => ShouldListAsync(Inside.NextTitles, songs);

    /// <summary>"Já passaram" tem estes pedidos, o mais novo primeiro, e mais nenhum.</summary>
    public Task ShouldListFinishedAsync(params BarSong[] songs) => ShouldListAsync(Inside.FinishedTitles, songs);

    /// <summary>Este texto aparece na Fila, no próximo trecho ou num dos seguintes.</summary>
    public Task UntilShownAsync(string text) => Waiting.UntilAsync($"o celular da comanda {comanda} mostra “{text}”", async () =>
    {
        await Queue.WaitForNewsAsync();
        return await Queue.Shown(text).CountAsync() > 0;
    });

    public Task MarkPageAsync() => page.EvaluateAsync("() => { window.__desdeAntesDaQueda = true; }");

    /// <summary>A página é a que <see cref="MarkPageAsync"/> marcou: ninguém recarregou nem entrou de novo.</summary>
    public async Task ShouldBeSamePageAsync() => (await page.EvaluateAsync<bool>(NotReloaded)).Should().BeTrue("ninguém entrou de novo");

    internal static Task ShouldListAsync(ILocator titles, BarSong[] songs) => songs.Length == 0
        ? Expect(titles).ToHaveCountAsync(0)
        : Expect(titles).ToHaveTextAsync(songs.Select(song => song.Title));
}
