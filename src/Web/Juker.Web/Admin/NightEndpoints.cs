using System.Globalization;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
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

/// <summary>A página "Resumo da noite" (SPEC-0039). O bar é sempre o da sessão da equipe.</summary>
internal sealed class NightEndpoints : IWebEndpoints
{
    public const string Address = "/admin/noite";

    private const string DateFormat = "yyyy-MM-dd";
    private const int MaxMisses = 10;

    public void Map(IEndpointRouteBuilder routes) => routes.MapGet(Address, OpenAsync).RequireAuthorization(AccessPolicies.Staff);

    /// <summary>O endereço do resumo desta noite.</summary>
    public static string AddressOf(DateOnly night) => $"{Address}?data={night.ToString(DateFormat, CultureInfo.InvariantCulture)}";

    private static async Task<IResult> OpenAsync(
        HttpContext http,
        [FromServices] IQueueModule queue,
        [FromServices] ISessionsModule sessions,
        [FromServices] ICatalogModule catalog,
        [FromQuery(Name = "data")] string? date,
        CancellationToken ct)
    {
        DateOnly? chosen = null;
        if (date is not null)
        {
            if (!DateOnly.TryParseExact(date, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
            {
                return http.SeeOther(Address);
            }

            chosen = night;
        }

        var venue = http.Features.GetRequiredFeature<StaffIdentity>().Venue;
        var summary = await queue.GetNightSummaryAsync(venue, chosen, ct).ConfigureAwait(false);
        if (summary.Night < summary.FirstNight || summary.Night > summary.LastNight)
        {
            return http.SeeOther(Address);
        }

        var entered = await sessions.CountComandasAsync(venue, summary.Night, ct).ConfigureAwait(false);
        var misses = await catalog.ListSearchMissesAsync(venue, summary.Night, MaxMisses, ct).ConfigureAwait(false);
        return new RazorComponentResult<NightPage>(new { Model = new NightModel(summary, entered, misses) });
    }
}
