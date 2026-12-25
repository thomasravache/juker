using Juker.Host.Testing;
using Juker.Infrastructure.Security;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace Juker.Host.Security;

/// <summary>Encaixe da segurança no <c>Program.cs</c> (SPEC-0009): quem passa em cada rota, antes de o código dela rodar.</summary>
internal static class SecurityExtensions
{
    private static readonly string[] Policies = [AccessPolicies.Guest, AccessPolicies.Staff, AccessPolicies.Tv];

    public static WebApplicationBuilder AddJukerSecurity(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSingleton(SecuritySettings.Read(builder.Configuration, builder.Environment));
        builder.Services.AddSingleton<IAttemptLimiter, AttemptLimiter>();

        // Para corpo sem tamanho declarado, que só dá para medir lendo.
        builder.Services.Configure<KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = RequestGuards.MaxBodySize);

        // No E2E a opção do ASP.NET continua valendo: a trava de /_test/** conta com ela (SPEC-0033:IT-08).
        if (!builder.Environment.IsE2E())
        {
            builder.Services.IgnoreAspNetForwardedHeaders();
        }

        builder.Services.AddJukerSessions();

        return builder;
    }

    public static WebApplication UseJukerSecurity(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // A ordem é a do contrato (SPEC-0009, seção 6).
        var settings = app.Services.GetRequiredService<SecuritySettings>();
        app.UseTrustedProxies(settings);
        app.UseSecurityHeaders();
        app.UseBodySizeLimit();
        app.UseOriginCheck(settings);

        // Os dois aqui, e não por conta do .NET, que os poria no começo de tudo.
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseGuestRateLimit();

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
