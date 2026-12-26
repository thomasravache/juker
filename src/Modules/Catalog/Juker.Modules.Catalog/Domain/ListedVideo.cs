namespace Juker.Modules.Catalog.Domain;

/// <summary>Um vídeo da playlist ou do canal, com o que decide se ele toca no bar (SPEC-0016, seção 6).</summary>
public sealed record ListedVideo
{
    /// <summary>O código de 11 caracteres do vídeo.</summary>
    public required string Id { get; init; }

    public required string Title { get; init; }

    /// <summary>O nome do canal.</summary>
    public required string Channel { get; init; }

    /// <summary>A duração; nula quando não veio.</summary>
    public TimeSpan? Duration { get; init; }

    /// <summary>Se é privado. O não listado não é.</summary>
    public bool IsPrivate { get; init; }

    /// <summary>Se pode tocar fora do site de onde veio.</summary>
    public bool IsEmbeddable { get; init; }

    public bool IsAgeRestricted { get; init; }

    public bool IsBlockedInBrazil { get; init; }

    public bool IsMadeForKids { get; init; }

    /// <summary>Se é uma transmissão que está no ar ou ainda vai começar.</summary>
    public bool IsLiveNow { get; init; }
}
