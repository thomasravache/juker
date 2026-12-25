using Juker.Infrastructure;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Playback.Features.GetQrCode;
using Juker.Modules.Playback.Features.Sync;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace Juker.Modules.Playback;

/// <summary>As duas rotas da TV. O bar é sempre o da sessão dela.</summary>
internal static class TvEndpoints
{
    public const string QrPath = "/api/v1/tv/qr.svg";

    private const string SyncPath = "/api/v1/tv/sync";

    private static readonly Error BadRequest = new("BAD_REQUEST", "Dados inválidos.", ErrorType.Validation);

    public static void MapTvEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(SyncPath, SyncAsync).RequireAuthorization(AccessPolicies.Tv);
        endpoints.MapGet(QrPath, GetQrCodeAsync).RequireAuthorization(AccessPolicies.Tv);
    }

    private static async Task<IResult> SyncAsync(
        SyncRequest request,
        HttpContext http,
        TenantScope tenant,
        IConfiguration configuration,
        ICommandHandler<SyncCommand, SyncReply> sync,
        CancellationToken cancellationToken)
    {
        if (request.ToBeat() is not { } beat)
        {
            return Result.Failure(BadRequest).ToHttpResult();
        }

        var venue = UseVenue(http, tenant);
        var reply = await sync.Handle(new SyncCommand(venue, beat, SiteOf(http.Request, configuration)), cancellationToken).ConfigureAwait(false);
        return reply.ToHttpResult(TypedResults.Ok);
    }

    private static async Task<IResult> GetQrCodeAsync(
        HttpContext http,
        TenantScope tenant,
        IConfiguration configuration,
        IQueryHandler<GetQrCodeQuery, string> getQrCode,
        CancellationToken cancellationToken)
    {
        var venue = UseVenue(http, tenant);
        var svg = await getQrCode.Handle(new GetQrCodeQuery(venue, SiteOf(http.Request, configuration)), cancellationToken).ConfigureAwait(false);
        http.Response.Headers.CacheControl = "no-store";
        return svg.ToHttpResult(text => TypedResults.Text(text, "image/svg+xml"));
    }

    private static VenueId UseVenue(HttpContext http, TenantScope tenant)
    {
        var venue = http.Features.GetRequiredFeature<TvIdentity>().Venue;
        tenant.Use(venue);
        return venue;
    }

    private static string SiteOf(HttpRequest request, IConfiguration configuration) =>
        configuration["Juker:PublicUrl"] is { } publicUrl && !string.IsNullOrWhiteSpace(publicUrl)
            ? publicUrl
            : $"{request.Scheme}://{request.Host.ToUriComponent()}";
}
