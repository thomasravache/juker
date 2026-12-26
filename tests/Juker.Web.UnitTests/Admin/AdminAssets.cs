using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.StaticAssets;

namespace Juker.Web.UnitTests.Admin;

/// <summary>Os endereços dos arquivos que estão no <c>wwwroot</c> do repositório, para a página poder carregar o script dela.</summary>
internal static class AdminAssets
{
    public static AssetLinks Links() => new(new DefaultEndpointDataSource(WebFiles().Select(MapAsset)));

    private static IEnumerable<string> WebFiles()
    {
        var root = Path.Combine(FindRepository(), "src", "Web", "Juker.Web", "wwwroot");
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'));
    }

    private static RouteEndpoint MapAsset(string file)
    {
        var asset = new StaticAssetDescriptor { Route = file, AssetPath = file, Properties = [new StaticAssetProperty("label", file)] };
        return new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse(file), 0, new EndpointMetadataCollection(asset), file);
    }

    private static string FindRepository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Juker.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"Juker.slnx não encontrado acima de '{AppContext.BaseDirectory}'.");
    }
}
