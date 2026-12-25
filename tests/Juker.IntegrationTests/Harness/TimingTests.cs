using Xunit;

namespace Juker.IntegrationTests.Harness;

/// <summary>
/// Coleção dos testes que medem o relógio de verdade contra um limite: a entrega do outbox (SPEC-0004:IT-06) e o clone
/// do banco (SPEC-0003:IT-04). Com a paralelização desligada, o xUnit a executa sozinha, depois das que rodam em
/// paralelo: o tempo medido é o do código, e não o da carga do restante da suíte.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingTests
{
    public const string Name = "Medição de tempo";
}
