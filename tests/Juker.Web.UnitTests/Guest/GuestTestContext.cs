using Bunit;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Juker.Web.Guest;
using Juker.Web.UnitTests.Tv;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Web.UnitTests.Guest;

/// <summary>Desenha as telas do cliente, que são só função do modelo.</summary>
public abstract class GuestTestContext : BunitContext
{
    protected GuestTestContext() => Services.AddSingleton(RepositoryAssets.Links());

    private protected GuestScreen DrawEntry(
        string? comanda = null, string? code = null, Error? refusal = null, bool hasEnded = false, string venueName = Night.VenueName) =>
        GuestScreen.Of(Render<EntryPage>(parameters => parameters
            .Add(page => page.Venue, Night.Rock with { Name = venueName })
            .Add(page => page.HasEnded, hasEnded)
            .Add(page => page.Comanda, comanda)
            .Add(page => page.Code, code)
            .Add(page => page.Refusal, refusal)));

    /// <param name="model">O bar agora.</param>
    /// <param name="query">O texto procurado, ou nulo para as sugestões.</param>
    /// <param name="error">O texto do pedido recusado.</param>
    /// <param name="songs">O que aparece na lista.</param>
    private protected GuestScreen DrawSearch(GuestModel model, string? query, string? error, params MediaItem[] songs) =>
        GuestScreen.Of(Render<SearchPage>(parameters => parameters
            .Add(page => page.Model, model)
            .Add(page => page.Songs, songs)
            .Add(page => page.Query, query)
            .Add(page => page.Error, error)));

    /// <summary>Buscar com as músicas de fora do catálogo.</summary>
    /// <param name="searchesLeft">Quantas buscas a comanda ainda tem, ou nulo se o bar não aceita músicas de fora.</param>
    private protected GuestScreen DrawSearchOutside(GuestModel model, string? query, int? searchesLeft, params MediaItem[] songs) =>
        GuestScreen.Of(Render<SearchPage>(parameters => parameters
            .Add(page => page.Model, model)
            .Add(page => page.Songs, songs)
            .Add(page => page.Query, query)
            .Add(page => page.SearchesLeft, searchesLeft)));

    /// <summary>Buscar com o Modo karaokê ligado ou desligado neste aparelho.</summary>
    /// <param name="searchesLeft">Quantas buscas a comanda ainda tem, ou nulo se o bar não aceita músicas de fora.</param>
    private protected GuestScreen DrawSearchIn(bool karaoke, GuestModel model, string? query, int? searchesLeft, params MediaItem[] songs) =>
        GuestScreen.Of(Render<SearchPage>(parameters => parameters
            .Add(page => page.Model, model)
            .Add(page => page.Songs, songs)
            .Add(page => page.Query, query)
            .Add(page => page.SearchesLeft, searchesLeft)
            .Add(page => page.Karaoke, karaoke)));

    /// <summary>Só o trecho de Buscar, como <c>/b/rock/buscar/trecho</c> o devolve.</summary>
    /// <param name="searchesLeft">Quantas buscas a comanda ainda tem, ou nulo se o bar não aceita músicas de fora.</param>
    private protected GuestScreen DrawSearchFragment(
        GuestModel model, string? query, int? searchesLeft, bool karaoke = false, params MediaItem[] songs) =>
        GuestScreen.Of(Render<SearchFragment>(parameters => parameters
            .Add(fragment => fragment.Model, model)
            .Add(fragment => fragment.Songs, songs)
            .Add(fragment => fragment.Query, query)
            .Add(fragment => fragment.SearchesLeft, searchesLeft)
            .Add(fragment => fragment.Karaoke, karaoke)));

    /// <summary>O que uma busca fora do catálogo trouxe.</summary>
    private protected GuestScreen DrawResults(GuestModel model, ExternalResults results) =>
        GuestScreen.Of(Render<ExternalResultsPage>(parameters => parameters
            .Add(page => page.Model, model)
            .Add(page => page.Results, results)));

    /// <summary>A tela Minhas, com o que este aparelho já pediu.</summary>
    private protected GuestScreen DrawMySongs(GuestModel model, string? error, params MediaItem[] songs) =>
        GuestScreen.Of(Render<MySongsPage>(parameters => parameters
            .Add(page => page.Model, model)
            .Add(page => page.Songs, songs)
            .Add(page => page.Error, error)));

    /// <summary>Só o trecho, como <c>/b/rock/fila/trecho</c> o devolve.</summary>
    /// <param name="votes">Os votos da comanda: o pedido e 1 ou -1.</param>
    private protected GuestScreen DrawFragment(
        GuestModel model,
        IReadOnlyList<FinishedItem>? finished = null,
        Guid? newRequest = null,
        IReadOnlyDictionary<Guid, int>? votes = null) =>
        GuestScreen.Of(Render<QueueFragment>(parameters => parameters
            .Add(fragment => fragment.Model, model)
            .Add(fragment => fragment.Finished, finished ?? [])
            .Add(fragment => fragment.Votes, votes ?? new Dictionary<Guid, int>())
            .Add(fragment => fragment.NewRequest, newRequest)));

    /// <summary>A tela Fila inteira, com o trecho dentro.</summary>
    private protected GuestScreen DrawQueue(
        GuestModel model, IReadOnlyList<FinishedItem>? finished = null, Guid? newRequest = null, string? error = null) =>
        GuestScreen.Of(Render<QueuePage>(parameters => parameters
            .Add(page => page.Model, model)
            .Add(page => page.Finished, finished ?? [])
            .Add(page => page.NewRequest, newRequest)
            .Add(page => page.Error, error)));
}
