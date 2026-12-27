namespace Juker.Modules.Catalog.Domain;

/// <summary>
/// Quais músicas são conferidas nesta vez, em que ordem e em que chamadas (SPEC-0038, seção 6). O que passa do teto fica para a
/// vez seguinte.
/// </summary>
public static class CheckTurn
{
    // O máximo da API por chamada.
    private const int SongsPerCall = 50;

    // De uma cota de 10.000 unidades por dia, que as buscas dividem com a conferência.
    private const int MaxCalls = 200;

    // Menos que um dia, para a tarefa que mudou um pouco de hora não pular ninguém.
    private static readonly TimeSpan Freshness = TimeSpan.FromHours(20);

    /// <summary>A vez da tarefa diária: as fora do ar e as que têm mais de 20 horas sem conferência. Cada grupo é uma chamada.</summary>
    public static IReadOnlyList<IReadOnlyList<CheckedSong>> Daily(IEnumerable<CheckedSong> songs, DateTimeOffset now) =>
        Everything(songs.Where(song => !song.Available || now - song.CheckedAt > Freshness));

    /// <summary>A vez do comando: todas. Cada grupo é uma chamada.</summary>
    public static IReadOnlyList<IReadOnlyList<CheckedSong>> Everything(IEnumerable<CheckedSong> songs) =>
    [
        .. songs
            .OrderBy(song => song.Available)
            .ThenBy(song => song.CheckedAt)
            .ThenBy(song => song.ExternalId, StringComparer.Ordinal)
            .Take(MaxCalls * SongsPerCall)
            .Chunk(SongsPerCall),
    ];
}
