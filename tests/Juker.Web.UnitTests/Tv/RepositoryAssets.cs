using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.StaticAssets;

namespace Juker.Web.UnitTests.Tv;

/// <summary>Os endereços dos arquivos que estão no <c>wwwroot</c> do repositório, como o host os mapeia.</summary>
internal static class RepositoryAssets
{
    /// <summary>A impressão digital de mentira de todo arquivo.</summary>
    public const string Fingerprint = "f1n6er";

    public static AssetLinks Links() => new(new DefaultEndpointDataSource(TvScripts.WebFiles().Select(MapAsset)));

    private static RouteEndpoint MapAsset(string file)
    {
        var route = $"{Path.ChangeExtension(file, null)}.{Fingerprint}{Path.GetExtension(file)}";
        var asset = new StaticAssetDescriptor
        {
            Route = route,
            AssetPath = file,
            Properties = [new StaticAssetProperty("label", file)],
        };
        return new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse(route), 0, new EndpointMetadataCollection(asset), file);
    }
}
