using ArchUnitNET.Domain;
using Type = System.Type;

namespace Juker.ArchitectureTests.Rules;

/// <summary>
/// ARQ-09 — tipo que herda de <c>ComponentBase</c> não depende de interface de <c>.Contracts</c>: só a rota chama os
/// módulos, e a página recebe o modelo pronto (SPEC-0007).
/// </summary>
public sealed class ComponentContractsRule : IArchitectureRule
{
    private const string ComponentBase = "Microsoft.AspNetCore.Components.ComponentBase";

    public string Id => "ARQ-09";

    public IReadOnlyList<RuleViolation> Evaluate(ArchitectureSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);

        // A herança vem da reflexão: o ArchUnitNET não carrega os assemblies do ASP.NET, por onde passa a de um layout.
        var components = ArchitectureSubject.ReflectedTypes(subject.ProductionAssemblies)
            .Where(IsComponent)
            .Select(type => type.FullName!)
            .ToHashSet(StringComparer.Ordinal);
        var origins = subject.ProductionTypes.Where(type => IsPartOf(components, type.FullName));
        return DependencyScan.Find(Id, origins, (_, target) =>
            target is Interface && JukerNamespaces.IsContracts(TypeNames.Namespace(target))
                ? $"o componente depende de {target.FullName}; só a rota chama os módulos, e o componente recebe o modelo pronto"
                : null);
    }

    // Pelo nome, porque o assembly pode ter sido carregado em outro contexto.
    private static bool IsComponent(Type type)
    {
        for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
        {
            if (string.Equals(parent.FullName, ComponentBase, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // O próprio componente ou um tipo dentro dele, como o que o compilador gera para uma lambda.
    private static bool IsPartOf(HashSet<string> components, string fullName)
    {
        for (var end = fullName.Length; end > 0; end = fullName.LastIndexOf('+', end - 1))
        {
            if (components.Contains(fullName[..end]))
            {
                return true;
            }
        }

        return false;
    }
}
