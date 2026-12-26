using System.Reflection;
using Juker.IntegrationTests.Tooling;

namespace Juker.IntegrationTests.Package;

/// <summary>A parte do ensaio que roda no navegador, num <c>dotnet test</c> aninhado contra o pacote (SPEC-0036).</summary>
internal static class NestedRehearsal
{
    /// <summary>
    /// Roda os testes do <c>Juker.E2ETests</c> com esta tag <c>Spec</c>, já compilados (<c>--no-build</c>), com as quatro variáveis
    /// deste bar. A tela sai em inglês e sem cores, que o <c>dotnet test</c> liga quando percebe o GitHub, com a saída também de quem
    /// passou e o resumo no fim.
    /// </summary>
    /// <param name="testId">A tag, como <c>SPEC-0036:IT-04</c>.</param>
    public static Task<ScriptResult> RunAsync(string testId, BarPackage package, PackageVenue venue, CancellationToken cancellationToken)
    {
        var configuration = typeof(NestedRehearsal).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        return ChildProcess.RunAsync(
            "dotnet",
            [
                "test", "--project", "tests/Juker.E2ETests", "-c", configuration, "--no-build",
                "--filter-trait", $"Spec={testId}", "--output", "Detailed", "--no-ansi",
            ],
            RepositoryPaths.Root,
            cancellationToken,
            environment: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["JUKER_E2E_BASE_URL"] = package.PublicUrl,
                ["JUKER_E2E_VENUE"] = venue.Slug,
                ["JUKER_E2E_USER"] = venue.UserName,
                ["JUKER_E2E_PASSWORD"] = venue.Password,
                ["DOTNET_CLI_UI_LANGUAGE"] = "en",
            });
    }
}
