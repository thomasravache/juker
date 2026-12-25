namespace Juker.Modules.Playback.Contracts;

/// <summary>Situação da TV do bar.</summary>
public sealed record PlayerStatus
{
    /// <summary>Se este bar tem uma TV conectada.</summary>
    public required bool Connected { get; init; }

    /// <summary>Se a TV falou com o Juker nos últimos 15 segundos.</summary>
    public required bool Online { get; init; }

    public DateTimeOffset? LastSeenAt { get; init; }

    public required bool Paused { get; init; }

    public DateTimeOffset? PausedAt { get; init; }

    /// <summary>Ponto da música que toca.</summary>
    public required TimeSpan Position { get; init; }

    public PlayerProblem? Problem { get; init; }
}
