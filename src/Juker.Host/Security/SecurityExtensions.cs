namespace Juker.Host.Security;

/// <summary>Encaixe das sessões e da autorização no <c>Program.cs</c>; a SPEC-0009 preenche.</summary>
internal static class SecurityExtensions
{
    public static WebApplicationBuilder AddJukerSecurity(this WebApplicationBuilder builder) => builder;

    public static WebApplication UseJukerSecurity(this WebApplication app) => app;
}
