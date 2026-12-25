using System.Security.Claims;
using System.Text.Encodings.Web;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Juker.Host.Security;

/// <summary>
/// Os três acessos (ADR-0022), um esquema para cada política: lê o código no cookie e pergunta ao módulo dono de quem ele
/// é, a cada requisição, para que sair valha na hora.
/// </summary>
internal sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : SignInAuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private static readonly Action<ILogger, string, string, string, Exception?> LogCookieNotWritten =
        LoggerMessage.Define<string, string, string>(
            LogLevel.Warning,
            new EventId(1, nameof(LogCookieNotWritten)),
            "Cookie de {Politica} não gravado: {Esquema}://{Endereco} não é HTTPS. Confira o proxy e Juker:TrustedProxies");

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (CookieName() is not { } name || !Request.Cookies.TryGetValue(name, out var token) || string.IsNullOrEmpty(token))
        {
            return AuthenticateResult.NoResult();
        }

        return Scheme.Name switch
        {
            AccessPolicies.Guest => await ReadGuestAsync(token).ConfigureAwait(false),
            AccessPolicies.Staff => Service<IStaffAccounts>() is { } accounts
                ? Entered(token, await accounts.FindSessionAsync(token, Context.RequestAborted).ConfigureAwait(false))
                : AuthenticateResult.NoResult(),
            _ => Service<IPlaybackModule>() is { } playback
                ? Entered(token, await playback.FindTvAsync(token, Context.RequestAborted).ConfigureAwait(false))
                : AuthenticateResult.NoResult(),
        };
    }

    protected override Task HandleSignInAsync(ClaimsPrincipal user, AuthenticationProperties? properties)
    {
        var token = AccessSession.TokenOf(user)
            ?? throw new InvalidOperationException("Para entrar, use AccessSession.FromToken com o código da sessão.");
        if (CookieName() is { } name)
        {
            Response.Cookies.Append(name, token, CookieOptions(properties?.ExpiresUtc));
        }
        else
        {
            WarnCookieNotWritten();
        }

        return Task.CompletedTask;
    }

    protected override Task HandleSignOutAsync(AuthenticationProperties? properties)
    {
        if (CookieName() is { } name)
        {
            Response.Cookies.Delete(name, CookieOptions(expires: null));
        }
        else
        {
            WarnCookieNotWritten();
        }

        return Task.CompletedTask;
    }

    private async Task<AuthenticateResult> ReadGuestAsync(string token)
    {
        if (Service<ISessionsModule>() is not { } sessions)
        {
            return AuthenticateResult.NoResult();
        }

        var guest = await sessions.FindSessionAsync(token, Context.RequestAborted).ConfigureAwait(false);

        // Sessão de outro bar vale como não ter entrado neste endereço.
        return guest is null || await IsVenueOfAddressAsync(guest.Venue).ConfigureAwait(false)
            ? Entered(token, guest)
            : AuthenticateResult.NoResult();
    }

    private async Task<bool> IsVenueOfAddressAsync(VenueId venue)
    {
        if (!GuestAddress.Contains(Request.Path))
        {
            return true;
        }

        return GuestAddress.SlugOf(Context) is { } slug
            && Service<IVenuesModule>() is { } venues
            && await venues.FindBySlugAsync(slug, Context.RequestAborted).ConfigureAwait(false) is { } found
            && found.Id == venue;
    }

    private AuthenticateResult Entered<TIdentity>(string token, TIdentity? identity)
        where TIdentity : class
    {
        if (identity is null)
        {
            return AuthenticateResult.Fail("O código de sessão não vale mais.");
        }

        Context.Features.Set(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(AccessSession.FromToken(token), Scheme.Name));
    }

    // Os módulos entram um por vez: o que não está registrado vale como sem sessão.
    private T? Service<T>()
        where T : class => Context.RequestServices.GetService<T>();

    // Nulo em HTTP fora de localhost: ali o código passaria aberto pela rede.
    private string? CookieName()
    {
        var name = Scheme.Name switch
        {
            AccessPolicies.Guest => "juker-cliente",
            AccessPolicies.Staff => "juker-equipe",
            _ => "juker-tv",
        };

        if (Request.IsHttps)
        {
            return $"__Host-{name}";
        }

        return string.Equals(Request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase) ? name : null;
    }

    private CookieOptions CookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        Secure = Request.IsHttps,
        Expires = expires,
    };

    private void WarnCookieNotWritten() =>
        LogCookieNotWritten(Logger, Scheme.Name, Request.Scheme, Request.Host.ToUriComponent(), null);
}
