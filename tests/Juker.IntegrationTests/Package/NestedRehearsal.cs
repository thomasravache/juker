#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0036): lança NotImplementedException até a implementação

namespace Juker.IntegrationTests.Package;

/// <summary>A parte do ensaio que roda no navegador, num <c>dotnet test</c> aninhado contra o pacote (SPEC-0036).</summary>
internal static class NestedRehearsal
{
    /// <summary>
    /// Roda os testes do <c>Juker.E2ETests</c> com esta tag <c>Spec</c>, já compilados (<c>--no-build</c>), com as quatro variáveis
    /// deste bar. A tela sai em inglês, com a saída também de quem passou e o resumo no fim.
    /// </summary>
    /// <param name="testId">A tag, como <c>SPEC-0036:IT-04</c>.</param>
    public static Task<ScriptResult> RunAsync(string testId, BarPackage package, PackageVenue venue, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
