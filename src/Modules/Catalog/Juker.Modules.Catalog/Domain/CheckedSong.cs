namespace Juker.Modules.Catalog.Domain;

/// <summary>Uma música importada, como a conferência diária a vê e a deixa (SPEC-0038, seção 6).</summary>
public sealed record CheckedSong
{
    /// <summary>O código do vídeo no fornecedor.</summary>
    public required string ExternalId { get; init; }

    public required string Title { get; init; }

    public required string Artist { get; init; }

    public required TimeSpan Duration { get; init; }

    /// <summary>Falso quando o vídeo está fora do ar em todos os bares.</summary>
    public required bool Available { get; init; }

    /// <summary>Quantas vezes a TV a tirou do ar desde a última importação.</summary>
    public int TvFailures { get; init; }

    /// <summary>A hora da última conferência; importar conta como uma.</summary>
    public required DateTimeOffset CheckedAt { get; init; }

    /// <summary>O último título que o fornecedor respondeu, ou nulo se ele ainda não respondeu desde a importação.</summary>
    public string? LastTitle { get; init; }

    /// <summary>O último canal que o fornecedor respondeu, ou nulo como em <see cref="LastTitle"/>.</summary>
    public string? LastChannel { get; init; }
}
