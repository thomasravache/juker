using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Components;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Web.Admin;

/// <summary>
/// O painel inteiro, que pede a sessão da equipe e o aceite dos termos de uso (SPEC-0047). Página nova entra nesta lista e já
/// nasce fechada. De fora ficam só entrar, sair e os próprios termos.
/// </summary>
internal sealed class PanelEndpoints : IWebEndpoints
{
    private static readonly IPanelEndpoints[] Pages = [new NowEndpoints(), new NightEndpoints(), new SettingsEndpoints()];

    public void Map(IEndpointRouteBuilder routes)
    {
        var panel = routes.MapGroup("").RequireAuthorization(AccessPolicies.Staff).AddEndpointFilter(RequireTermsAsync);
        foreach (var page in Pages)
        {
            page.Map(panel);
        }
    }

    // O trecho ao vivo também passa por aqui: com o 303, o js/live.js abre a página de novo, e ela leva aos termos.
    private static async ValueTask<object?> RequireTermsAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var venue = http.Features.GetRequiredFeature<StaffIdentity>().Venue;
        var terms = await http.RequestServices.GetRequiredService<IVenuesModule>().GetTermsAsync(venue, http.RequestAborted).ConfigureAwait(false);
        return terms.Accepted ? await next(context).ConfigureAwait(false) : http.SeeOther(TermsEndpoints.Address);
    }
}
