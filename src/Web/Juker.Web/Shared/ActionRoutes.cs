using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Juker.Web.Components;

internal static class ActionRoutes
{
    /// <summary>
    /// Uma ação de formulário. Depois de uma recusa, o endereço dela fica no navegador: aberto de novo, por GET, ele leva à tela da
    /// ação, com o mesmo acesso e sem fazer nada (SPEC-0049).
    /// </summary>
    /// <param name="screen">O endereço da tela.</param>
    public static void MapAction(this IEndpointRouteBuilder routes, string address, Func<HttpContext, string> screen, Delegate action)
    {
        routes.MapPost(address, action);
        routes.MapGet(address, (HttpContext http) => http.SeeOther(screen(http)));
    }
}
