using System.Globalization;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Components;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Juker.Web.Guest;

/// <summary>
/// Buscar, também no YouTube (SPEC-0014), pedir, também por um link (SPEC-0046), acompanhar a fila e sair (SPEC-0024), votar
/// (SPEC-0019) e pedir de novo (SPEC-0041). O bar, a comanda e o aparelho são sempre os da sessão; o Modo karaokê vem do cookie
/// do aparelho (SPEC-0017). O trecho de Buscar responde a quem digita (SPEC-0054). Deu certo, 303; a regra recusou, 422, ou 429
/// no limite da comanda, com a mesma tela e o texto do erro.
/// </summary>
internal sealed class InsideEndpoints : IWebEndpoints
{
    private const int MinQuery = 2;
    private const int MaxSuggestions = 20;
    private const string SongNotFound = "Não achamos essa música.";
    private const string InvalidVote = "Voto inválido.";

    public void Map(IEndpointRouteBuilder routes)
    {
        var guest = routes.MapGroup("/b/{slug}").RequireAuthorization(AccessPolicies.Guest);
        guest.MapGet("/buscar", SearchAsync);
        guest.MapGet("/buscar/trecho", ReadResultsAsync);
        guest.MapAction("/karaoke", Search, SwitchKaraokeAsync);
        guest.MapAction("/youtube", Search, SearchOutsideAsync);
        guest.MapGet("/youtube/{searchId:guid}", OpenResultsAsync);
        guest.MapAction("/pedidos", Search, RequestAsync);
        guest.MapAction("/link", Search, RequestByLinkAsync);
        guest.MapGet("/fila", OpenQueueAsync);
        guest.MapGet("/fila/trecho", ReadFragmentAsync);
        guest.MapGet("/minhas", OpenMySongsAsync);
        guest.MapAction("/pedidos/{id:guid}/remover", Queue, RemoveAsync);
        guest.MapAction("/pedidos/{id:guid}/voto", Queue, VoteAsync);
        guest.MapAction("/sair", Queue, LeaveAsync);

        static string Search(HttpContext http) => $"{AddressOf(http)}/buscar";
        static string Queue(HttpContext http) => $"{AddressOf(http)}/fila";
    }

    private static Task<IResult> SearchAsync(HttpContext http, [AsParameters] GuestModules modules, [FromQuery(Name = "q")] string? query) =>
        SearchPageAsync(http, modules, StatusCodes.Status200OK, query);

    private static async Task<IResult> ReadResultsAsync(
        HttpContext http,
        [AsParameters] GuestModules modules,
        [FromQuery(Name = "q")] string? query,
        [FromQuery(Name = "parou")] string? stopped)
    {
        // Só o texto parado conta: o que ainda está sendo digitado encheria "Procuraram e não acharam" de pedaços.
        var (model, songs, text, left, karaoke) = await ReadSearchAsync(http, modules, query, countMiss: stopped is "1").ConfigureAwait(false);
        http.Response.Headers.CacheControl = "no-store";
        return new RazorComponentResult<SearchFragment>(
            new { Model = model, Songs = songs, Query = text, SearchesLeft = left, Karaoke = karaoke });
    }

    /// <summary>Liga ou desliga o modo e volta para a mesma busca. Outro valor não muda nada.</summary>
    private static async Task<IResult> SwitchKaraokeAsync(
        HttpContext http, [AsParameters] GuestModules modules, GuestForm form, CancellationToken ct)
    {
        var venue = (await modules.Venues.FindAsync(GuestOf(http).Venue, ct).ConfigureAwait(false))!;
        if (form.KaraokeSwitch is "1")
        {
            var rules = await modules.Venues.GetRulesAsync(venue.Id, ct).ConfigureAwait(false);
            KaraokeCookie.TurnOn(http, venue, rules.NightOf(modules.Time.GetUtcNow()));
        }
        else if (form.KaraokeSwitch is "0")
        {
            KaraokeCookie.TurnOff(http, venue);
        }

        // O endereço é o do cookie: num /b/ROCK, o navegador não o mandaria de volta.
        var search = $"/b/{venue.Slug}/buscar";
        return http.SeeOther(string.IsNullOrEmpty(form.Query) ? search : $"{search}?q={Uri.EscapeDataString(form.Query)}");
    }

    private static async Task<IResult> SearchOutsideAsync(
        HttpContext http, [AsParameters] GuestModules modules, GuestForm form, CancellationToken ct)
    {
        var guest = GuestOf(http);
        var rules = await modules.Venues.GetRulesAsync(guest.Venue, ct).ConfigureAwait(false);
        var searched = await modules.Externals.SearchAsync(guest, form.Query ?? "", IsKaraokeOn(http, modules, rules), ct).ConfigureAwait(false);
        if (searched.IsFailure)
        {
            return await SearchPageAsync(http, modules, StatusOf(searched.Error!), form.Query, searched.Error!.Message).ConfigureAwait(false);
        }

        // Sem código, o texto era curto demais e nada foi procurado.
        var results = searched.Value;
        return http.SeeOther(results.SearchId == Guid.Empty
            ? $"{AddressOf(http)}/buscar?q={Uri.EscapeDataString(results.Text)}"
            : $"{AddressOf(http)}/youtube/{results.SearchId}");
    }

    private static async Task<IResult> OpenResultsAsync(
        HttpContext http, [AsParameters] GuestModules modules, [FromRoute] Guid searchId, CancellationToken ct) =>
        await modules.Externals.FindSearchAsync(GuestOf(http), searchId, ct).ConfigureAwait(false) is { } results
            ? await ResultsPageAsync(http, modules, StatusCodes.Status200OK, results).ConfigureAwait(false)
            : http.SeeOther($"{AddressOf(http)}/buscar");

    private static async Task<IResult> RequestAsync(HttpContext http, [AsParameters] GuestModules modules, GuestForm form, CancellationToken ct)
    {
        if (!Guid.TryParse(form.MediaId, out var song))
        {
            return await RefuseAsync(SongNotFound).ConfigureAwait(false);
        }

        var guest = GuestOf(http);
        if (IdOf(form.SearchId) is { } from
            && await modules.Externals.FindSearchAsync(guest, from, ct).ConfigureAwait(false) is { Karaoke: true })
        {
            // Antes do pedido, que copia o tipo da música.
            await modules.Externals.MarkKaraokeAsync(guest, song, ct).ConfigureAwait(false);
        }

        var added = await modules.Queue.AddAsync(guest, song, ct).ConfigureAwait(false);
        return added.IsSuccess
            ? http.SeeOther($"{AddressOf(http)}/fila?novo={added.Value.RequestId}")
            : await RefuseAsync(added.Error!.Message).ConfigureAwait(false);

        // A música recusada volta para a tela de onde saiu: Minhas, a página de uma busca no YouTube ou Buscar.
        async Task<IResult> RefuseAsync(string error)
        {
            if (string.Equals(form.Origin, MySongsPage.Origin, StringComparison.Ordinal))
            {
                return await MySongsPageAsync(http, modules, StatusCodes.Status422UnprocessableEntity, error).ConfigureAwait(false);
            }

            return IdOf(form.SearchId) is { } searchId
                && await modules.Externals.FindSearchAsync(GuestOf(http), searchId, ct).ConfigureAwait(false) is { } results
                    ? await ResultsPageAsync(http, modules, StatusCodes.Status422UnprocessableEntity, results, error).ConfigureAwait(false)
                    : await SearchPageAsync(http, modules, StatusCodes.Status422UnprocessableEntity, form.Query, error).ConfigureAwait(false);
        }
    }

    private static async Task<IResult> RequestByLinkAsync(
        HttpContext http, [AsParameters] GuestModules modules, GuestForm form, CancellationToken ct)
    {
        var guest = GuestOf(http);
        var link = form.Link ?? "";
        var found = await modules.Externals.AddByLinkAsync(guest, link, ct).ConfigureAwait(false);
        if (found.IsFailure)
        {
            return await RefuseAsync(found.Error!).ConfigureAwait(false);
        }

        var added = await modules.Queue.AddAsync(guest, found.Value.MediaId, ct).ConfigureAwait(false);
        return added.IsSuccess
            ? http.SeeOther($"{AddressOf(http)}/fila?novo={added.Value.RequestId}")
            : await RefuseAsync(added.Error!).ConfigureAwait(false);

        // Só o link que não vale é erro do campo; os outros ficam no alto da tela.
        Task<IResult> RefuseAsync(Error error) => error.Type is ErrorType.Validation
            ? SearchPageAsync(http, modules, StatusOf(error), query: null, link: link, linkError: error.Message)
            : SearchPageAsync(http, modules, StatusOf(error), query: null, error.Message, link);
    }

    private static Task<IResult> OpenQueueAsync(HttpContext http, [AsParameters] GuestModules modules, [FromQuery(Name = "novo")] string? added) =>
        QueuePageAsync(http, modules, StatusCodes.Status200OK, added: IdOf(added));

    private static async Task<IResult> ReadFragmentAsync(
        HttpContext http, [AsParameters] GuestModules modules, [FromQuery(Name = "novo")] string? added, CancellationToken ct)
    {
        var (model, finished, votes) = await ReadQueueAsync(GuestOf(http), modules, ct).ConfigureAwait(false);
        return new RazorComponentResult<QueueFragment>(new { Model = model, Finished = finished, Votes = votes, NewRequest = IdOf(added) });
    }

    private static Task<IResult> OpenMySongsAsync(HttpContext http, [AsParameters] GuestModules modules) =>
        MySongsPageAsync(http, modules, StatusCodes.Status200OK);

    private static async Task<IResult> RemoveAsync(HttpContext http, [AsParameters] GuestModules modules, [FromRoute] Guid id, CancellationToken ct)
    {
        var removed = await modules.Queue.RemoveOwnAsync(GuestOf(http), id, ct).ConfigureAwait(false);
        return removed.IsSuccess
            ? http.SeeOther($"{AddressOf(http)}/fila")
            : await QueuePageAsync(http, modules, StatusCodes.Status422UnprocessableEntity, removed.Error!.Message).ConfigureAwait(false);
    }

    private static async Task<IResult> VoteAsync(
        HttpContext http, [AsParameters] GuestModules modules, [FromRoute] Guid id, GuestForm form, CancellationToken ct)
    {
        if (!int.TryParse(form.Vote, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
        {
            return await RefuseAsync(InvalidVote).ConfigureAwait(false);
        }

        var voted = await modules.Queue.VoteAsync(GuestOf(http), id, value, ct).ConfigureAwait(false);
        return voted.IsSuccess
            ? http.SeeOther($"{AddressOf(http)}/fila#pedido-{id}")
            : await RefuseAsync(voted.Error!.Message).ConfigureAwait(false);

        Task<IResult> RefuseAsync(string error) => QueuePageAsync(http, modules, StatusCodes.Status422UnprocessableEntity, error);
    }

    private static async Task<IResult> LeaveAsync(HttpContext http, [AsParameters] GuestModules modules, CancellationToken ct)
    {
        // Sair para entrar com outro número contornaria o bloqueio.
        var guest = GuestOf(http);
        if (await modules.Blocks.IsBlockedAsync(guest.Venue, guest.Comanda, ct).ConfigureAwait(false))
        {
            return await QueuePageAsync(http, modules, StatusCodes.Status422UnprocessableEntity, GuestBands.Blocked).ConfigureAwait(false);
        }

        // Sem o token da requisição: sair vale mesmo que a pessoa feche a página no meio.
        await modules.Sessions.LeaveAsync(AccessSession.TokenOf(http.User)!, CancellationToken.None).ConfigureAwait(false);
        await http.SignOutAsync(AccessPolicies.Guest).ConfigureAwait(false);
        return http.SeeOther(AddressOf(http));
    }

    private static int StatusOf(Error error) => error.Type is ErrorType.TooManyRequests
        ? StatusCodes.Status429TooManyRequests
        : StatusCodes.Status422UnprocessableEntity;

    private static async Task<IResult> SearchPageAsync(
        HttpContext http, GuestModules modules, int status, string? query, string? error = null, string? link = null, string? linkError = null)
    {
        var (model, songs, text, left, karaoke) = await ReadSearchAsync(http, modules, query, countMiss: true).ConfigureAwait(false);
        return new RazorComponentResult<SearchPage>(
            new
            {
                Model = model,
                Songs = songs,
                Query = text,
                Error = error,
                SearchesLeft = left,
                Karaoke = karaoke,
                Link = link,
                LinkError = linkError,
            })
        {
            StatusCode = status,
        };
    }

    private static async Task<(GuestModel Model, IReadOnlyList<MediaItem> Songs, string? Text, int? SearchesLeft, bool Karaoke)> ReadSearchAsync(
        HttpContext http, GuestModules modules, string? query, bool countMiss)
    {
        var model = await modules.ReadAsync(GuestOf(http), http.RequestAborted).ConfigureAwait(false);
        var text = query?.Trim() is { Length: >= MinQuery } typed ? typed : null;
        var karaoke = IsKaraokeOn(http, modules, model.Rules);
        var songs = text is null
            ? await SuggestAsync(modules.Catalog, model, karaoke, http.RequestAborted).ConfigureAwait(false)
            : await modules.Catalog.SearchAsync(model.Venue.Id, text, karaoke, countMiss, http.RequestAborted).ConfigureAwait(false);
        var left = await CountSearchesLeftAsync(modules.Externals, model, http.RequestAborted).ConfigureAwait(false);
        return (model, songs, text, left, karaoke);
    }

    private static bool IsKaraokeOn(HttpContext http, GuestModules modules, VenueRules rules) =>
        KaraokeCookie.IsOn(http, rules.NightOf(modules.Time.GetUtcNow()));

    // Nulo esconde o botão do YouTube e o campo do link.
    private static async Task<int?> CountSearchesLeftAsync(IExternalCatalog externals, GuestModel model, CancellationToken ct) =>
        !model.IsBlocked && await externals.IsEnabledAsync(model.Venue.Id, ct).ConfigureAwait(false)
            ? await externals.CountSearchesLeftAsync(model.Guest, ct).ConfigureAwait(false)
            : null;

    private static async Task<IResult> ResultsPageAsync(
        HttpContext http, GuestModules modules, int status, ExternalResults results, string? error = null)
    {
        var model = await modules.ReadAsync(GuestOf(http), http.RequestAborted).ConfigureAwait(false);
        return new RazorComponentResult<ExternalResultsPage>(new { Model = model, Results = results, Error = error }) { StatusCode = status };
    }

    // A playlist da casa traz também as que passam do limite de duração, e o pedido delas seria recusado.
    private static async Task<IReadOnlyList<MediaItem>> SuggestAsync(
        ICatalogModule catalog, GuestModel model, bool karaoke, CancellationToken ct)
    {
        var house = await catalog.GetHousePlaylistAsync(model.Venue.Id, ct).ConfigureAwait(false);
        return
        [
            .. house
                .Where(song => song.Duration <= model.Rules.MaxVideoDuration && (!karaoke || song.Kind == MediaKind.Karaoke))
                .Take(MaxSuggestions),
        ];
    }

    private static async Task<IResult> QueuePageAsync(
        HttpContext http, GuestModules modules, int status, string? error = null, Guid? added = null)
    {
        var (model, finished, votes) = await ReadQueueAsync(GuestOf(http), modules, http.RequestAborted).ConfigureAwait(false);
        if (model.IsBlocked && string.Equals(error, GuestBands.Blocked, StringComparison.Ordinal))
        {
            // A faixa do trecho ao vivo já diz o mesmo. Com o erro na página, a atualização seguinte repetiria o texto (SPEC-0052).
            error = null;
        }

        return new RazorComponentResult<QueuePage>(
            new { Model = model, Finished = finished, Votes = votes, NewRequest = added, Error = error })
        {
            StatusCode = status,
        };
    }

    private static async Task<(GuestModel Model, IReadOnlyList<FinishedItem> Finished, IReadOnlyDictionary<Guid, int> Votes)> ReadQueueAsync(
        GuestIdentity guest, GuestModules modules, CancellationToken ct)
    {
        var model = await modules.ReadAsync(guest, ct).ConfigureAwait(false);
        var finished = await modules.Queue.ListFinishedAsync(guest, QueueFragment.MaxFinished, ct).ConfigureAwait(false);
        var votes = await modules.Queue.ListVotesAsync(guest, ct).ConfigureAwait(false);
        return (model, finished, votes);
    }

    private static async Task<IResult> MySongsPageAsync(HttpContext http, GuestModules modules, int status, string? error = null)
    {
        var guest = GuestOf(http);
        var model = await modules.ReadAsync(guest, http.RequestAborted).ConfigureAwait(false);
        var songs = await modules.Queue.ListByDeviceAsync(guest, MySongsPage.MaxSongs, http.RequestAborted).ConfigureAwait(false);
        return new RazorComponentResult<MySongsPage>(new { Model = model, Songs = songs, Error = error }) { StatusCode = status };
    }

    private static Guid? IdOf(string? text) => Guid.TryParse(text, out var id) ? id : null;

    private static GuestIdentity GuestOf(HttpContext http) => http.Features.GetRequiredFeature<GuestIdentity>();

    // O slug da rota é o do bar da sessão, talvez com maiúscula: quem conferiu foi a política.
    private static string AddressOf(HttpContext http) => $"/b/{Uri.EscapeDataString((string)http.GetRouteValue("slug")!)}";
}
