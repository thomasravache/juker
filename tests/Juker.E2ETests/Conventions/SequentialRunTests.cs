using AwesomeAssertions;
using Xunit;
using Xunit.Sdk;
using Xunit.v3;

namespace Juker.E2ETests.Conventions;

[Trait("Category", "Unit")]
public sealed class SequentialRunTests
{
    [Fact]
    [Trait("Spec", "SPEC-0031:UT-04")]
    public void Nenhuma_classe_dos_E2E_roda_ao_mesmo_tempo_que_outra()
    {
        // Dado o assembly Juker.E2ETests, quando o xUnit lê a configuração de execução dele
        var assembly = TestContext.Current.TestAssembly.Should().BeAssignableTo<IXunitTestAssembly>().Subject;

        // Então o paralelismo está desligado (o relógio do servidor é um só para todas as classes)
        assembly.ParallelMode.Should().Be(ParallelMode.None);
    }
}
