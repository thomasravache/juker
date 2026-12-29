using System.Globalization;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Components;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Juker.Web.Admin;

/// <summary>
/// A tela "Agora" e as ações dela (SPEC-0023). Cada ação leva o pedido ou a música que a pessoa viu, e o bar é sempre o da
/// sessão. Deu certo, 303 para a tela; a regra recusou, 422 com a mesma tela e o texto do erro.
/// </summary>
internal sealed class NowEndpoints : IPanelEndpoints
{
    public const string Address = "/admin";

    private const string SongNotFound = "Não achamos essa música.";
    private const string InvalidComanda = "Comanda inválida.";

    public void Map(IEndpointRouteBuilder panel)
    {
        var admin = panel.MapGroup(Address);
        admin.MapGet("", OpenAsync);
        admin.MapGet("/trecho", ReadFragmentAsync);
        admin.MapAction("/pular", Screen, SkipAsync);
        admin.MapAction("/pausar", Screen, PauseAsync);
        admin.MapAction("/continuar", Screen, ResumeAsync);
        admin.MapAction("/pedidos", Screen, SetAcceptingAsync);
        admin.MapAction("/youtube", Screen, SetExternalSongsAsync);
        admin.MapAction("/fila/{id:guid}/remover", Screen, RemoveAsync);
        admin.MapAction("/vetar", Screen, BanAsync);
        admin.MapAction("/vetar/desfazer", Screen, UndoBanAsync);
        admin.MapAction("/bloquear", Screen, BlockAsync);
        admin.MapAction("/desbloquear", Screen, UnblockAsync);
        admin.MapAction("/recomecar", Screen, StartOverAsync);

        static string Screen(HttpContext http) => Address;
    }

    private static async Task<IResult> OpenAsync(
        HttpContext http, [AsParameters] NowModules modules, [FromQuery(Name = "vetada")] string? banned, CancellationToken ct)
    {
        var song = await FindSongAsync(http, modules.Catalog, banned, ct).ConfigureAwait(false);
        return await PageAsync(http, modules, StatusCodes.Status200OK, banned: song is { Playable: false } ? song : null).ConfigureAwait(false);
    }

    private static async Task<IResult> ReadFragmentAsync(HttpContext http, [AsParameters] NowModules modules, CancellationToken ct)
    {
        var model = await modules.ReadAsync(VenueOf(http), http.Request.Host, ct).ConfigureAwait(false);
        return new RazorComponentResult<NowFragment>(new { Model = model });
    }

    private static async Task<IResult> SkipAsync(HttpContext http, [FromServices] IPlaybackModule playback, NowForm form, CancellationToken ct)
    {
        if (Guid.TryParse(form.RequestId, out var request))
        {
            await playback.SkipAsync(VenueOf(http), request, ct).ConfigureAwait(false);
        }

        return http.SeeOther(Address);
    }

    private static Task<IResult> PauseAsync(HttpContext http, [FromServices] IPlaybackModule playback, CancellationToken ct) =>
        SetPausedAsync(http, playback, paused: true, ct);

    private static Task<IResult> ResumeAsync(HttpContext http, [FromServices] IPlaybackModule playback, CancellationToken ct) =>
        SetPausedAsync(http, playback, paused: false, ct);

    private static async Task<IResult> SetPausedAsync(HttpContext http, IPlaybackModule playback, bool paused, CancellationToken ct)
    {
        await playback.SetPausedAsync(VenueOf(http), paused, ct).ConfigureAwait(false);
        return http.SeeOther(Address);
    }

    private static async Task<IResult> SetAcceptingAsync(HttpContext http, [FromServices] IQueueModule queue, NowForm form, CancellationToken ct)
    {
        if (form.Accepting is "0" or "1")
        {
            await queue.SetAcceptingRequestsAsync(VenueOf(http), form.Accepting is "1", ct).ConfigureAwait(false);
        }

        return http.SeeOther(Address);
    }

    private static async Task<IResult> SetExternalSongsAsync(
        HttpContext http, [FromServices] IExternalCatalog externals, NowForm form, CancellationToken ct)
    {
        if (form.Accepting is "0" or "1")
        {
            await externals.SetEnabledAsync(VenueOf(http), form.Accepting is "1", ct).ConfigureAwait(false);
        }

        return http.SeeOther(Address);
    }

    private static async Task<IResult> RemoveAsync(HttpContext http, [AsParameters] NowModules modules, [FromRoute] Guid id, CancellationToken ct)
    {
        var removed = await modules.Queue.RemoveAsync(VenueOf(http), id, ct).ConfigureAwait(false);
        return removed.IsSuccess ? http.SeeOther(Address) : await RefuseAsync(http, modules, removed.Error!.Message).ConfigureAwait(false);
    }

    private static async Task<IResult> BanAsync(HttpContext http, [AsParameters] NowModules modules, NowForm form, CancellationToken ct)
    {
        if (await FindSongAsync(http, modules.Catalog, form.MediaId, ct).ConfigureAwait(false) is not { } song)
        {
            return await RefuseAsync(http, modules, SongNotFound).ConfigureAwait(false);
        }

        if (!Guid.TryParse(form.RequestId, out var request))
        {
            return http.SeeOther(Address);
        }

        // Sem o token da requisição: se a pessoa fecha a página no meio, a música vetada não pode ficar na fila.
        var venue = VenueOf(http);
        await modules.Catalog.SetBannedAsync(venue, song.MediaId, banned: true, CancellationToken.None).ConfigureAwait(false);
        var removed = await modules.Queue.RemoveAsync(venue, request, CancellationToken.None).ConfigureAwait(false);
        if (removed.IsFailure)
        {
            await modules.Playback.SkipAsync(venue, request, CancellationToken.None).ConfigureAwait(false);
        }

        return http.SeeOther($"{Address}?vetada={song.MediaId}");
    }

    private static async Task<IResult> UndoBanAsync(HttpContext http, [AsParameters] NowModules modules, NowForm form, CancellationToken ct)
    {
        if (await FindSongAsync(http, modules.Catalog, form.MediaId, ct).ConfigureAwait(false) is not { } song)
        {
            return await RefuseAsync(http, modules, SongNotFound).ConfigureAwait(false);
        }

        await modules.Catalog.SetBannedAsync(VenueOf(http), song.MediaId, banned: false, ct).ConfigureAwait(false);
        return http.SeeOther(Address);
    }

    private static async Task<IResult> BlockAsync(HttpContext http, [AsParameters] NowModules modules, NowForm form, CancellationToken ct)
    {
        if (ComandaOf(form.Comanda) is not { } comanda)
        {
            return await RefuseAsync(http, modules, InvalidComanda, form.Comanda).ConfigureAwait(false);
        }

        var blocked = await modules.Blocks.BlockAsync(VenueOf(http), comanda, ct).ConfigureAwait(false);
        return blocked.IsSuccess
            ? http.SeeOther(Address)
            : await RefuseAsync(http, modules, blocked.Error!.Message, form.Comanda).ConfigureAwait(false);
    }

    private static async Task<IResult> UnblockAsync(HttpContext http, [AsParameters] NowModules modules, NowForm form, CancellationToken ct)
    {
        if (ComandaOf(form.Comanda) is not { } comanda)
        {
            return await RefuseAsync(http, modules, InvalidComanda).ConfigureAwait(false);
        }

        await modules.Blocks.UnblockAsync(VenueOf(http), comanda, ct).ConfigureAwait(false);
        return http.SeeOther(Address);
    }

    private static async Task<IResult> StartOverAsync(HttpContext http, [AsParameters] NowModules modules)
    {
        // Sem o token da requisição: com o código já trocado, a fila antiga não pode ficar.
        var venue = VenueOf(http);
        await modules.Sessions.ResetAsync(venue, CancellationToken.None).ConfigureAwait(false);
        await modules.Queue.ClearAsync(venue, CancellationToken.None).ConfigureAwait(false);
        return http.SeeOther(Address);
    }

    private static Task<IResult> RefuseAsync(HttpContext http, NowModules modules, string error, string? comanda = null) =>
        PageAsync(http, modules, StatusCodes.Status422UnprocessableEntity, error, comanda);

    private static async Task<IResult> PageAsync(
        HttpContext http, NowModules modules, int status, string? error = null, string? comanda = null, MediaItem? banned = null)
    {
        var venue = VenueOf(http);
        var info = await modules.Venues.FindAsync(venue, http.RequestAborted).ConfigureAwait(false);
        var model = await modules.ReadAsync(venue, http.Request.Host, http.RequestAborted).ConfigureAwait(false);
        var health = await modules.Catalog.GetHealthAsync(venue, http.RequestAborted).ConfigureAwait(false);
        return new RazorComponentResult<NowPage>(
            new { VenueName = info!.Name, Model = model, Error = error, Comanda = comanda, Banned = banned, health.OldestCheck })
        {
            StatusCode = status,
        };
    }

    private static async Task<MediaItem?> FindSongAsync(HttpContext http, ICatalogModule catalog, string? mediaId, CancellationToken ct) =>
        Guid.TryParse(mediaId, out var id) ? await catalog.FindAsync(VenueOf(http), id, ct).ConfigureAwait(false) : null;

    // Só algarismos, como no campo da tela. A faixa do bar quem confere é o módulo.
    private static int? ComandaOf(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var comanda) ? comanda : null;

    private static VenueId VenueOf(HttpContext http) => http.Features.GetRequiredFeature<StaffIdentity>().Venue;
}
