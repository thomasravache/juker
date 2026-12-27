#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0038): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Domain;

/// <summary>
/// Quais músicas são conferidas nesta vez, em que ordem e em que chamadas (SPEC-0038, seção 6). O que passa do teto fica para a
/// vez seguinte.
/// </summary>
public static class CheckTurn
{
    /// <summary>A vez da tarefa diária: as fora do ar e as que têm mais de 20 horas sem conferência. Cada grupo é uma chamada.</summary>
    public static IReadOnlyList<IReadOnlyList<CheckedSong>> Daily(IEnumerable<CheckedSong> songs, DateTimeOffset now) =>
        throw new NotImplementedException();

    /// <summary>A vez do comando: todas. Cada grupo é uma chamada.</summary>
    public static IReadOnlyList<IReadOnlyList<CheckedSong>> Everything(IEnumerable<CheckedSong> songs) => throw new NotImplementedException();
}
