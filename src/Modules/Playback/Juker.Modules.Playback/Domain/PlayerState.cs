namespace Juker.Modules.Playback.Domain;

/// <summary>O que fica guardado de cada bar entre uma batida e outra. Quem sabe o que toca é a fila.</summary>
public sealed record PlayerState
{
    /// <summary>A hora da última batida; nula se nunca houve.</summary>
    public DateTimeOffset? LastSeenAt { get; init; }

    /// <summary>O problema que a última batida informou.</summary>
    public BeatProblem? Problem { get; init; }

    /// <summary>Quando pausaram. A pausa de outra noite não vale.</summary>
    public DateTimeOffset? PausedAt { get; init; }

    /// <summary>De que pedido é a <see cref="Position"/>.</summary>
    public Guid? PositionOf { get; init; }

    public TimeSpan Position { get; init; }

    /// <summary>De quando se conta o tempo sem a posição mudar.</summary>
    public DateTimeOffset? StillSince { get; init; }

    /// <summary>Falhas seguidas.</summary>
    public int Failures { get; init; }

    /// <summary>As músicas (<c>MediaId</c>) recusadas que ainda não têm prova do defeito.</summary>
    public IReadOnlyList<Guid> Suspects { get; init; } = [];

    /// <summary>A hora da próxima tentativa, com o freio ligado.</summary>
    public DateTimeOffset? RetryAt { get; init; }
}
