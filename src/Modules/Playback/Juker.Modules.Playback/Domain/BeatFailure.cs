namespace Juker.Modules.Playback.Domain;

/// <summary>Por que a música falhou na TV.</summary>
public enum BeatFailure
{
    /// <summary>O fornecedor recusou o vídeo.</summary>
    Unavailable,

    /// <summary>O player errou.</summary>
    Broken,

    /// <summary>O vídeo parou de avançar.</summary>
    Stalled,
}
