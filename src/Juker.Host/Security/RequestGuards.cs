using Juker.Infrastructure.Security;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Authorization;

namespace Juker.Host.Security;

/// <summary>As recusas que não dependem de quem é a pessoa: tamanho, origem e ritmo (SPEC-0009, seção 6).</summary>
internal static class RequestGuards
{
    /// <summary>64 KB: o maior envio do Juker é um formulário pequeno.</summary>
    public const long MaxBodySize = 65_536;

    private const string SecFetchSite = "Sec-Fetch-Site";

    private static readonly AttemptRule GuestRequests = new("guest-requests", 120, TimeSpan.FromMinutes(1));

    private static readonly Action<ILogger, string, string, string, string, Exception?> LogCrossSite =
        LoggerMessage.Define<string, string, string, string>(
            LogLevel.Warning,
            new EventId(1, nameof(LogCrossSite)),
            "CROSS_SITE: {Metodo} {Caminho} recusado, com Origin {Origem} e endereço do site {EnderecoDoSite}");

    public static void UseBodySizeLimit(this WebApplication app) => app.Use((http, next) =>
        http.Request.ContentLength > MaxBodySize && !Refusal.IsReExecuted(http)
            ? Refusal.WriteAsync(http, StatusCodes.Status413PayloadTooLarge, "BODY_TOO_LARGE", "Esse envio é grande demais.")
            : next(http));

    /// <summary>A regra de origem do ADR-0022, no lugar do token de formulário.</summary>
    public static void UseOriginCheck(this WebApplication app, SecuritySettings settings)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(RequestGuards).FullName!);
        app.Use((http, next) =>
        {
            var site = settings.PublicUrl ?? $"{http.Request.Scheme}://{http.Request.Host.ToUriComponent()}";
            if (Refusal.IsReExecuted(http) || IsFromSite(http.Request, site))
            {
                return next(http);
            }

            // O caminho vai codificado: uma quebra de linha nele não pode virar outra linha do log.
            LogCrossSite(logger, http.Request.Method, http.Request.Path.ToUriComponent(), http.Request.Headers.Origin.ToString(), site, null);
            return Refusal.WriteAsync(
                http, StatusCodes.Status403Forbidden, "CROSS_SITE", "Não deu para fazer isso a partir de outro site.");
        });
    }

    /// <summary>Freia a sessão de cliente que pede páginas demais. Vem depois da política: só conta quem entrou.</summary>
    public static void UseGuestRateLimit(this WebApplication app)
    {
        var limiter = app.Services.GetRequiredService<IAttemptLimiter>();
        app.Use((http, next) =>
            IsGuestRoute(http.GetEndpoint())
            && AccessSession.TokenOf(http.User) is { } token
            && !limiter.TryReserve(GuestRequests, Convert.ToHexString(SessionToken.Hash(token)))
                ? Refusal.WriteAsync(
                    http,
                    StatusCodes.Status429TooManyRequests,
                    "RATE_LIMITED",
                    "Muitos toques em pouco tempo. Espere um minuto e tente de novo.")
                : next(http));
    }

    private static bool IsFromSite(HttpRequest request, string site)
    {
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
        {
            return true;
        }

        if (request.Headers.TryGetValue(SecFetchSite, out var fetchSite))
        {
            return fetchSite.ToString() is "same-origin" or "none";
        }

        // Sem nenhum dos dois não é navegador, e o ataque depende do navegador da vítima.
        return !request.Headers.TryGetValue("Origin", out var origin)
            || string.Equals(origin.ToString(), site, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsGuestRoute(Endpoint? endpoint) =>
        endpoint?.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Any(data => string.Equals(data.Policy, AccessPolicies.Guest, StringComparison.Ordinal)) == true;
}
