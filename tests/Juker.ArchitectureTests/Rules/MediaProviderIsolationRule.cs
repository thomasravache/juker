namespace Juker.ArchitectureTests.Rules;

/// <summary>ARQ-07 — tipos YouTube só em <c>Juker.Modules.Catalog.Infrastructure</c> (ADR-0007).</summary>
/// <remarks>
/// "Tipo YouTube" é qualquer tipo cujo nome completo contenha <c>YouTube</c> (tipos próprios do provedor ou do SDK
/// do Google). Fora do lugar permitido, nenhum tipo pode ser um tipo YouTube nem depender de um. O player da TV é
/// JavaScript (ADR-0020) e não passa por esta regra.
/// </remarks>
public sealed class MediaProviderIsolationRule : IArchitectureRule
{
    private const string Provider = "YouTube";

    private const string Allowed = "Juker.Modules.Catalog.Infrastructure";

    public string Id => "ARQ-07";

    public IReadOnlyList<RuleViolation> Evaluate(ArchitectureSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var outside = subject.ProductionTypes
            .Where(type => !JukerNamespaces.IsWithin(TypeNames.Namespace(type), Allowed))
            .ToList();

        var declared = outside
            .Where(type => IsProviderType(type.FullName))
            .Select(type => new RuleViolation(Id, TypeNames.Offender(type), $"tipo do provedor {Provider} fora de {Allowed}"));

        var used = DependencyScan.Find(Id, outside, (_, target) =>
            IsProviderType(target.FullName) ? $"depende de {target.FullName}, tipo do provedor {Provider} (ADR-0007)" : null);

        return [.. declared.Concat(used).Distinct()];
    }

    private static bool IsProviderType(string fullName) => fullName.Contains(Provider, StringComparison.OrdinalIgnoreCase);
}
