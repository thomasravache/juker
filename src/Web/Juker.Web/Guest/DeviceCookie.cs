using Microsoft.AspNetCore.Http;

namespace Juker.Web.Guest;

/// <summary>O código aleatório do aparelho: diz de quem é cada pedido e não abre sessão (SPEC-0024).</summary>
internal static class DeviceCookie
{
    private const string Name = "juker-aparelho";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    /// <summary>O código que o aparelho mandou ou, sem ele ou malformado, um novo, que vai na resposta e nunca é renovado.</summary>
    public static Guid ReadOrCreate(HttpContext http)
    {
        var name = NameFor(http.Request);
        if (name is not null && Guid.TryParseExact(http.Request.Cookies[name], "D", out var known))
        {
            return known;
        }

        var device = Guid.NewGuid();
        if (name is not null)
        {
            http.Response.Cookies.Append(name, device.ToString(), new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                Secure = http.Request.IsHttps,
                MaxAge = Lifetime,
            });
        }

        return device;
    }

    // A regra dos cookies de sessão (SPEC-0009). Nulo em HTTP fora de localhost: ali o código passaria aberto pela rede.
    private static string? NameFor(HttpRequest request)
    {
        if (request.IsHttps)
        {
            return $"__Host-{Name}";
        }

        return string.Equals(request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase) ? Name : null;
    }
}
