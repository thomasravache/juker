using Microsoft.AspNetCore.HttpOverrides;

namespace Juker.Host.Security;

/// <summary>Endereço real atrás do proxy: só conexão das redes de <c>Juker:TrustedProxies</c> informa os <c>X-Forwarded-*</c>.</summary>
internal static class TrustedProxies
{
    /// <summary>
    /// Desarma o middleware que <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED=true</c> põe antes de todos e que acredita em
    /// qualquer conexão. Sem isso, quem chama escolheria a própria chave de rede e o endereço do site.
    /// </summary>
    public static void IgnoreAspNetForwardedHeaders(this IServiceCollection services) =>
        services.PostConfigure<ForwardedHeadersOptions>(options => options.ForwardedHeaders = ForwardedHeaders.None);

    public static void UseTrustedProxies(this WebApplication app, SecuritySettings settings)
    {
        // Com as listas vazias o ASP.NET confia em todo mundo: sem rede configurada, o middleware não entra.
        if (settings.TrustedProxies.Count == 0)
        {
            return;
        }

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
            ForwardLimit = 1,
        };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var network in settings.TrustedProxies)
        {
            options.KnownIPNetworks.Add(network);
        }

        // Conexão sem endereço não veio das redes, mas o ASP.NET a aceitaria. E na segunda passada o último valor já saiu
        // do cabeçalho: o que sobrou foi o cliente que escreveu.
        app.UseWhen(
            http => http.Connection.RemoteIpAddress is not null && !Refusal.IsReExecuted(http),
            branch => branch.UseForwardedHeaders(options));
    }
}
