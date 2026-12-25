using Microsoft.AspNetCore.Diagnostics;

namespace Juker.Host.Security;

/// <summary>Cabeçalhos de segurança em toda resposta, com os da TV liberando o player do YouTube (SPEC-0009, seção 6).</summary>
internal static class SecurityHeaders
{
    private const string Csp =
        "default-src 'self'; img-src 'self' https://i.ytimg.com; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    private const string TvCsp =
        Csp + "; script-src 'self' https://www.youtube.com https://s.ytimg.com; frame-src https://www.youtube.com";

    private const string Permissions = "camera=(), microphone=(), geolocation=()";
    private const string TvPermissions = Permissions + ", autoplay=(self \"https://www.youtube.com\")";

    public static void UseSecurityHeaders(this WebApplication app)
    {
        var isDevelopment = app.Environment.IsDevelopment();
        app.Use((http, next) =>
        {
            var isTv = RequestedPath(http).StartsWithSegments("/tv", StringComparison.OrdinalIgnoreCase);
            var strictTransport = http.Request.IsHttps && !isDevelopment && !http.Request.IsLocalhost();

            // Na hora de responder, porque o ASP.NET limpa a resposta quando dá erro. Atribuir, e não acrescentar, deixa um
            // valor só também na resposta reexecutada.
            http.Response.OnStarting(() =>
            {
                var headers = http.Response.Headers;
                headers.ContentSecurityPolicy = isTv ? TvCsp : Csp;
                headers["Permissions-Policy"] = isTv ? TvPermissions : Permissions;
                headers.XContentTypeOptions = "nosniff";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                if (strictTransport)
                {
                    headers.StrictTransportSecurity = "max-age=2592000";
                }

                return Task.CompletedTask;
            });

            return next(http);
        });
    }

    // O endereço que a pessoa pediu, e não o da página de erro desenhada no lugar dele.
    private static PathString RequestedPath(HttpContext http) =>
        http.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath
        ?? http.Features.Get<IExceptionHandlerFeature>()?.Path
        ?? http.Request.Path;
}
