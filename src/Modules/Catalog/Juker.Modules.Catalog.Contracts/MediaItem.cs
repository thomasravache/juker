namespace Juker.Modules.Catalog.Contracts;

/// <summary>Uma música do catálogo, como ela aparece nas telas.</summary>
public sealed record MediaItem
{
    public required Guid MediaId { get; init; }

    /// <summary>Quem fornece o vídeo (youtube).</summary>
    public required string Provider { get; init; }

    /// <summary>O código do vídeo no fornecedor.</summary>
    public required string ExternalId { get; init; }

    public required string Title { get; init; }

    public required string Artist { get; init; }

    public required MediaKind Kind { get; init; }

    public required TimeSpan Duration { get; init; }

    public Uri? Thumbnail { get; init; }

    /// <summary>Falso se o vídeo não toca mais ou se este bar o vetou.</summary>
    public required bool Playable { get; init; }
}
