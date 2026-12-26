using Xunit;

namespace Juker.IntegrationTests.Harness;

/// <summary>
/// Coleção dos testes que olham o <c>Console</c>, que é um só para o processo inteiro (SPEC-0016).
/// Com a paralelização desligada, o xUnit a executa sozinha: nenhum outro teste mexe no console enquanto ela o compara.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ProcessConsole
{
    public const string Name = "Console do processo";
}
