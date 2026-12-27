#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0040): FindErrors lança NotImplementedException até a implementação
namespace Juker.Modules.Venues.Contracts;

/// <summary>O que a equipe muda em Ajustes.</summary>
public sealed record VenueSettings
{
    public required string Name { get; init; }

    public required int ComandaMin { get; init; }

    public required int ComandaMax { get; init; }

    public required int MaxPendingPerComanda { get; init; }

    public required int MaxVideoMinutes { get; init; }

    public required int RepeatMinutes { get; init; }

    public required int VotesToRemove { get; init; }

    public required int ExternalSearchesPerComanda { get; init; }

    /// <summary>
    /// Nome da propriedade → texto do erro (a faixa de comandas usa a chave <see cref="ComandaMin"/>). Vazio: tudo vale.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> FindErrors() => throw new NotImplementedException();
}
