#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0007): lança NotImplementedException até a implementação
namespace Juker.ArchitectureTests.Rules;

/// <summary>
/// ARQ-09 — tipo que herda de <c>ComponentBase</c> não depende de interface de <c>.Contracts</c>: só a rota chama os
/// módulos, e a página recebe o modelo pronto (SPEC-0007).
/// </summary>
public sealed class ComponentContractsRule : IArchitectureRule
{
    public string Id => "ARQ-09";

    public IReadOnlyList<RuleViolation> Evaluate(ArchitectureSubject subject) => throw new NotImplementedException();
}
