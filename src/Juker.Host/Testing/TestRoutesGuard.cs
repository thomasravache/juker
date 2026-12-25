using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace Juker.Host.Testing;

/// <summary>
/// Trava de <c>/_test/**</c> (SPEC-0033): as rotas de teste não pedem senha, então só a própria máquina, sem proxy no
/// meio, chega nelas. Para os outros respondem 404 antes de a rota rodar e de alguém ler o corpo.
/// </summary>
internal static class TestRoutesGuard
{
    public static WebApplication UseTestRoutesGuard(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(E2ETestingSupport.RoutePrefix, StringComparison.OrdinalIgnoreCase)
                && !IsFromThisMachine(context))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return Task.CompletedTask;
            }

            return next(context);
        });

        return app;
    }

    // Cabeçalho encaminhado só serve para recusar. O X-Original-For aparece quando o ASP.NET já trocou o endereço da
    // conexão pelo do X-Forwarded-For (ASPNETCORE_FORWARDEDHEADERS_ENABLED) e apagou esse cabeçalho: o endereço que
    // sobrou foi quem chamou que escolheu. Sem endereço nenhum é o servidor de teste em memória.
    private static bool IsFromThisMachine(HttpContext context)
    {
        var headers = context.Request.Headers;
        if (headers.ContainsKey(ForwardedHeadersDefaults.XForwardedForHeaderName)
            || headers.ContainsKey(ForwardedHeadersDefaults.XOriginalForHeaderName))
        {
            return false;
        }

        return context.Connection.RemoteIpAddress is not { } address || IPAddress.IsLoopback(address);
    }
}
