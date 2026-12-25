using Juker.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Juker.Host.Security;

/// <summary>O que acontece com quem não tem acesso: a tela de entrada do endereço (303) ou 401.</summary>
internal sealed class AccessResultHandler : IAuthorizationMiddlewareResultHandler
{
    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        // Negar por padrão também pega endereço sem rota e método que a rota não aceita: o ASP.NET responde 404 ou 405.
        if (authorizeResult.Succeeded || context.GetEndpoint() is not RouteEndpoint)
        {
            return next(context);
        }

        if (EntryOf(context, policy) is { } entry)
        {
            context.Response.StatusCode = StatusCodes.Status303SeeOther;
            context.Response.Headers.Location = entry;
            return Task.CompletedTask;
        }

        return Refusal.WriteAsync(context, StatusCodes.Status401Unauthorized, "UNAUTHENTICATED", "Entre de novo para continuar.");
    }

    // Rota sem declaração cai na política que nega sempre, que não tem esquema: 401 em qualquer endereço.
    private static string? EntryOf(HttpContext http, AuthorizationPolicy policy)
    {
        if (Refusal.IsApi(http))
        {
            return null;
        }

        if (policy.AuthenticationSchemes.Contains(AccessPolicies.Staff, StringComparer.Ordinal))
        {
            return "/admin/entrar";
        }

        return policy.AuthenticationSchemes.Contains(AccessPolicies.Guest, StringComparer.Ordinal) && GuestAddress.SlugOf(http) is { } slug
            ? GuestAddress.EntryOf(slug)
            : null;
    }
}
