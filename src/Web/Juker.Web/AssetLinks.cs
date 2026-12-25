using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;

namespace Juker.Web;

/// <summary>Endereço com impressão digital de cada arquivo de <c>wwwroot</c>; dá erro com arquivo que não existe (SPEC-0007).</summary>
/// <param name="endpoints">As rotas do host, entre elas as do <c>MapStaticAssets</c>.</param>
public sealed class AssetLinks(EndpointDataSource endpoints)
{
    // Só no primeiro uso: quando este objeto nasce, o host pode ainda não ter mapeado as rotas.
    private readonly Lazy<Dictionary<string, string>> _links = new(() => Read(endpoints));

    public string this[string path] => _links.Value.TryGetValue(path, out var link)
        ? link
        : throw new KeyNotFoundException($"O arquivo {path} não existe em wwwroot.");

    // A rota com impressão digital guarda em "label" o nome do arquivo. As versões comprimidas repetem a rota.
    private static Dictionary<string, string> Read(EndpointDataSource endpoints)
    {
        var links = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var asset in endpoints.Endpoints.Select(endpoint => endpoint.Metadata.GetMetadata<StaticAssetDescriptor>()).OfType<StaticAssetDescriptor>())
        {
            if (asset.Properties.FirstOrDefault(property => string.Equals(property.Name, "label", StringComparison.Ordinal)) is { } label)
            {
                links[label.Value] = $"/{asset.Route}";
            }
        }

        return links;
    }
}
