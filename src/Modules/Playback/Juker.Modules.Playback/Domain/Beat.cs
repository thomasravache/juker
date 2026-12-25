namespace Juker.Modules.Playback.Domain;

/// <summary>O que a TV conta numa batida.</summary>
public sealed record Beat
{
    /// <summary>O pedido que a TV carregou; nulo se nenhum.</summary>
    public Guid? Playing { get; init; }

    public BeatState State { get; init; }

    /// <summary>Ponto do vídeo.</summary>
    public TimeSpan Position { get; init; }

    /// <summary>Quanto já tocou desde que a TV carregou este pedido.</summary>
    public TimeSpan Played { get; init; }

    public BeatFailure? Failure { get; init; }

    public BeatProblem? Problem { get; init; }
}
