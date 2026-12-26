using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Juker.Web.Components;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Juker.Web.Guest;

/// <summary>
/// Buscar e pedir (SPEC-0024). O bar, a comanda e o aparelho são sempre os da sessão. Deu certo, 303;
/// a regra recusou, 422 com a mesma tela e o texto do erro.
/// </summary>
internal sealed class InsideEndpoints : IWebEndpoints
{
    private const int MinQuery = 2;
    private const int MaxSuggestions = 20;
    private const string SongNotFound = "Não achamos essa música.";

    public void Map(IEndpointRouteBuilder routes)
    {
        var guest = routes.MapGroup("/b/{slug}").RequireAuthorization(AccessPolicies.Guest);
        guest.MapGet("/buscar", SearchAsync);
        guest.MapPost("/pedidos", RequestAsync);
    }

    private static Task<IResult> SearchAsync(HttpContext http, [AsParameters] GuestModules modules, [FromQuery(Name = "q")] string? query) =>
        SearchPageAsync(http, modules, StatusCodes.Status200OK, query);

    private static async Task<IResult> RequestAsync(HttpContext http, [AsParameters] GuestModules modules, GuestForm form, CancellationToken ct)
    {
        if (!Guid.TryParse(form.MediaId, out var song))
        {
            return await RefuseAsync(SongNotFound).ConfigureAwait(false);
        }

        var added = await modules.Queue.AddAsync(GuestOf(http), song, ct).ConfigureAwait(false);
        return added.IsSuccess
            ? http.SeeOther($"{AddressOf(http)}/fila?novo={added.Value.RequestId}")
            : await RefuseAsync(added.Error!.Message).ConfigureAwait(false);

        Task<IResult> RefuseAsync(string error) =>
            SearchPageAsync(http, modules, StatusCodes.Status422UnprocessableEntity, form.Query, error);
    }

    private static async Task<IResult> SearchPageAsync(HttpContext http, GuestModules modules, int status, string? query, string? error = null)
    {
        var model = await modules.ReadAsync(GuestOf(http), http.RequestAborted).ConfigureAwait(false);
        var text = query?.Trim() is { Length: >= MinQuery } typed ? typed : null;
        var songs = text is null
            ? await SuggestAsync(modules.Catalog, model, http.RequestAborted).ConfigureAwait(false)
            : await modules.Catalog.SearchAsync(model.Venue.Id, text, karaokeOnly: false, http.RequestAborted).ConfigureAwait(false);
        return new RazorComponentResult<SearchPage>(new { Model = model, Songs = songs, Query = text, Error = error }) { StatusCode = status };
    }

    // A playlist da casa traz também as que passam do limite de duração, e o pedido delas seria recusado.
    private static async Task<IReadOnlyList<MediaItem>> SuggestAsync(ICatalogModule catalog, GuestModel model, CancellationToken ct)
    {
        var house = await catalog.GetHousePlaylistAsync(model.Venue.Id, ct).ConfigureAwait(false);
        return [.. house.Where(song => song.Duration <= model.Rules.MaxVideoDuration).Take(MaxSuggestions)];
    }

    private static GuestIdentity GuestOf(HttpContext http) => http.Features.GetRequiredFeature<GuestIdentity>();

    // O slug da rota é o do bar da sessão, talvez com maiúscula: quem conferiu foi a política.
    private static string AddressOf(HttpContext http) => $"/b/{Uri.EscapeDataString((string)http.GetRouteValue("slug")!)}";
}
