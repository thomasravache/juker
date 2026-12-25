using AwesomeAssertions;
using Juker.ArchitectureTests.Rules;
using Xunit;

namespace Juker.ArchitectureTests;

/// <summary>ARQ-09 (SPEC-0007, seção 6): a regra detecta a violação do fixture e aprova a solução real.</summary>
[Trait("Category", "Architecture")]
public sealed class ComponentContracts
{
    [Fact]
    [Trait("Spec", "SPEC-0007:IT-05")]
    public void Componente_nao_recebe_interface_de_Contracts__detecta_a_violacao_do_fixture()
    {
        // Quando a regra avalia o assembly de fixture
        var violations = new ComponentContractsRule().Evaluate(ViolationsFixture.Subject());

        // Então aponta exatamente o componente e o layout que recebem a interface (não o QueueCard, que recebe só o dado,
        // nem o QueueEndpoints, que não é componente)
        violations.Should().OnlyContain(violation => violation.Rule == "ARQ-09");
        violations.Select(violation => violation.Offender).Distinct(StringComparer.Ordinal)
            .Should().BeEquivalentTo("Juker.Web.Components.QueueBoard", "Juker.Web.Components.QueueLayout");
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:IT-05")]
    public void Componente_nao_recebe_interface_de_Contracts__solucao_real_respeita_a_regra()
    {
        // Dado os assemblies reais da solução
        var subject = ArchitectureSubject.Solution();
        SolutionScope.ShouldCoverTheSolution(subject);

        // Quando a regra avalia, então não há violações
        var violations = new ComponentContractsRule().Evaluate(subject);
        violations.Should().BeEmpty();
    }
}
