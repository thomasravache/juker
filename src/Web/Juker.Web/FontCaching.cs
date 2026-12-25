using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticAssets;

namespace Juker.Web;

/// <summary>Cache das fontes, que o CSS chama pelo nome, sem impressão digital (SPEC-0007).</summary>
public static class FontCaching
{
    /// <summary>
    /// Um ano no navegador, só para <c>.woff2</c>: a versão está no nome do arquivo. Sem isso a letra piscaria a cada página.
    /// </summary>
    public static IEndpointConventionBuilder KeepFontsForAYear(this IEndpointConventionBuilder assets)
    {
        ArgumentNullException.ThrowIfNull(assets);

        assets.Add(endpoint =>
        {
            if (endpoint.RequestDelegate is { } send
                && endpoint.Metadata.OfType<StaticAssetDescriptor>().Any(asset => asset.Route.EndsWith(".woff2", StringComparison.Ordinal)))
            {
                endpoint.RequestDelegate = http =>
                {
                    http.Response.OnStarting(KeepForAYear, http.Response);
                    return send(http);
                };
            }
        });

        return assets;
    }

    // Na hora de responder: a lista de cabeçalhos do ASP.NET é fechada, e o no-cache dela entra antes.
    private static Task KeepForAYear(object state)
    {
        var response = (HttpResponse)state;
        if (response.StatusCode < StatusCodes.Status400BadRequest)
        {
            response.Headers.CacheControl = "max-age=31536000, immutable";
        }

        return Task.CompletedTask;
    }
}
