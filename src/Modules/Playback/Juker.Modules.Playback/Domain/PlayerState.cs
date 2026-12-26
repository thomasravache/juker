using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Playback.Domain;

/// <summary>O que fica guardado de cada bar entre uma batida e outra. Quem sabe o que toca é a fila.</summary>
public sealed record PlayerState
{
    private const int BrakeFailures = 3;

    private static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(15);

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

    /// <summary>Se o freio está ligado.</summary>
    internal bool IsBraked => Failures >= BrakeFailures;

    internal bool IsOnline(DateTimeOffset now) => now - LastSeenAt <= OnlineWindow;

    /// <summary>Se a TV consegue tocar agora: sem problema e sem o freio esperando.</summary>
    internal bool CanStart(DateTimeOffset now) => Problem is null && !IsWaiting(now);

    /// <summary>Se a hora da próxima tentativa ainda não chegou.</summary>
    internal bool IsWaiting(DateTimeOffset now) => RetryAt > now;

    /// <summary>O ponto deste pedido; zero se o guardado é de outro.</summary>
    internal TimeSpan PositionIn(Guid requestId) => PositionOf == requestId ? Position : TimeSpan.Zero;

    /// <summary>O estado como ele vale agora: a pausa de outra noite acabou na virada, e dali recomeça a conta da posição parada.</summary>
    internal PlayerState At(DateTimeOffset now, VenueRules rules) =>
        PausedAt is { } pausedAt && rules.NightOf(pausedAt) != rules.NightOf(now)
            ? this with { PausedAt = null, StillSince = Latest(StillSince, rules.NightEndsAt(pausedAt).ToUniversalTime()) }
            : this;

    internal static DateTimeOffset? Latest(DateTimeOffset? one, DateTimeOffset? other) => other is null || one > other ? one : other;
}
