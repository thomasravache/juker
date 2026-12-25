using Juker.Infrastructure.Security;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Juker.Host.Security;

/// <summary>Encaixe da segurança no <c>Program.cs</c> (SPEC-0009): quem passa em cada rota, antes de o código dela rodar.</summary>
internal static class SecurityExtensions
{
    private static readonly string[] Policies = [AccessPolicies.Guest, AccessPolicies.Staff, AccessPolicies.Tv];

    public static WebApplicationBuilder AddJukerSecurity(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSingleton<IAttemptLimiter, AttemptLimiter>();
        builder.Services.AddJukerSessions();

        return builder;
    }

    public static WebApplication UseJukerSecurity(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Os dois aqui, e não por conta do .NET, que os poria no começo de tudo.
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }

    private static void AddJukerSessions(this IServiceCollection services)
    {
        var authentication = services.AddAuthentication();
        var authorization = services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAssertion(_ => false).Build());
        foreach (var policy in Policies)
        {
            authentication.AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(policy, displayName: null, configureOptions: null);
            authorization.AddPolicy(policy, builder => builder.AddAuthenticationSchemes(policy).RequireAuthenticatedUser());
        }

        services.AddSingleton<IAuthorizationMiddlewareResultHandler, AccessResultHandler>();
    }
}
