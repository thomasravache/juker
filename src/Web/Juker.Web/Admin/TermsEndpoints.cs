using System.Globalization;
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

/// <summary>A página dos termos de uso (SPEC-0047). O bar e o nome de quem aceita são sempre os da sessão, nunca os do formulário.</summary>
internal sealed class TermsEndpoints : IWebEndpoints
{
    public const string Address = "/admin/termos";

    private const string BoxUnchecked = "Marque a caixa para continuar.";

    public void Map(IEndpointRouteBuilder routes)
    {
        var terms = routes.MapGroup(Address).RequireAuthorization(AccessPolicies.Staff);
        terms.MapGet("", OpenAsync);
        terms.MapPost("", AcceptAsync);
    }

    private static Task<IResult> OpenAsync(HttpContext http, [FromServices] IVenuesModule venues, CancellationToken ct) =>
        PageAsync(http, venues, StatusCodes.Status200OK, error: null, ct);

    private static async Task<IResult> AcceptAsync(HttpContext http, [FromServices] IVenuesModule venues, CancellationToken ct)
    {
        var fields = await http.ReadFieldsAsync().ConfigureAwait(false);
        if (!string.Equals(fields["aceito"], "1", StringComparison.Ordinal))
        {
            return await PageAsync(http, venues, StatusCodes.Status422UnprocessableEntity, BoxUnchecked, ct).ConfigureAwait(false);
        }

        // O que não é número fica 0, que nunca é a versão em vigor: quem recusa é o módulo.
        _ = int.TryParse(fields["versao"], NumberStyles.None, CultureInfo.InvariantCulture, out var version);
        var accepted = await venues.AcceptTermsAsync(StaffOf(http), version, ct).ConfigureAwait(false);
        return accepted.IsSuccess
            ? http.SeeOther(NowEndpoints.Address)
            : await PageAsync(http, venues, StatusCodes.Status422UnprocessableEntity, accepted.Error!.Message, ct).ConfigureAwait(false);
    }

    private static async Task<IResult> PageAsync(HttpContext http, IVenuesModule venues, int status, string? error, CancellationToken ct)
    {
        var venue = StaffOf(http).Venue;
        var terms = await venues.GetTermsAsync(venue, ct).ConfigureAwait(false);
        var rules = await venues.GetRulesAsync(venue, ct).ConfigureAwait(false);
        return new RazorComponentResult<TermsPage>(new { Model = new TermsModel(terms, rules.TimeZoneId, error) }) { StatusCode = status };
    }

    private static StaffIdentity StaffOf(HttpContext http) => http.Features.GetRequiredFeature<StaffIdentity>();
}
