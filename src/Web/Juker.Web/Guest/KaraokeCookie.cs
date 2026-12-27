using System.Globalization;
using Juker.Modules.Venues.Contracts;
using Microsoft.AspNetCore.Http;

namespace Juker.Web.Guest;

/// <summary>
/// O Modo karaokê deste aparelho neste bar (SPEC-0017). O valor é a noite em que ele foi ligado: quando ela vira, ele desliga
/// sozinho.
/// </summary>
internal static class KaraokeCookie
{
    private const string Name = "juker-karaoke";

    public static bool IsOn(HttpContext http, DateOnly tonight) =>
        string.Equals(http.Request.Cookies[Name], ValueOf(tonight), StringComparison.Ordinal);

    public static void TurnOn(HttpContext http, VenueInfo venue, DateOnly tonight) =>
        http.Response.Cookies.Append(Name, ValueOf(tonight), OptionsFor(http, venue));

    public static void TurnOff(HttpContext http, VenueInfo venue) => http.Response.Cookies.Delete(Name, OptionsFor(http, venue));

    private static string ValueOf(DateOnly night) => night.ToString("O", CultureInfo.InvariantCulture);

    // O navegador diferencia maiúscula no caminho: vale o slug do bar, e não o do endereço, que pode vir como /b/ROCK.
    private static CookieOptions OptionsFor(HttpContext http, VenueInfo venue) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Path = $"/b/{venue.Slug}",
        Secure = http.Request.IsHttps,
    };
}
