using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Playback.Domain;

/// <summary>O que o estado guardado mostra ao painel e à TV.</summary>
public static class PlayerView
{
    private static readonly TimeSpan MinStartAt = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StillLimit = TimeSpan.FromSeconds(30);

    /// <param name="state">O que está guardado do bar.</param>
    /// <param name="connected">Se há TV com código válido.</param>
    /// <param name="playing">A música atual, segundo a fila.</param>
    /// <param name="rules">As regras do bar, que dizem quando a noite vira.</param>
    /// <param name="now">A hora da leitura.</param>
    public static PlayerStatus StatusOf(PlayerState state, bool connected, QueueItem? playing, VenueRules rules, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(rules);

        var current = state.At(now, rules);
        var online = current.IsOnline(now);
        return new PlayerStatus
        {
            Connected = connected,
            Online = online,
            LastSeenAt = current.LastSeenAt,
            Paused = current.PausedAt is not null,
            PausedAt = current.PausedAt,
            Position = playing is null ? TimeSpan.Zero : current.PositionIn(playing.RequestId),
            Problem = online ? ProblemOf(current, playing, now) : null,
        };
    }

    /// <summary>De que ponto a TV deve tocar a música atual.</summary>
    public static TimeSpan StartAt(PlayerState state, QueueItem playing)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(playing);

        var position = state.PositionIn(playing.RequestId);
        return position < MinStartAt ? TimeSpan.Zero : position;
    }

    /// <summary>Segundos que faltam para a próxima tentativa, só com nada tocando e o freio esperando.</summary>
    public static int? RetryIn(PlayerState state, QueueItem? playing, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(state);

        return playing is null && state.IsWaiting(now) && state.RetryAt is { } retryAt
            ? (int)Math.Ceiling((retryAt - now).TotalSeconds)
            : null;
    }

    private static PlayerProblem? ProblemOf(PlayerState state, QueueItem? playing, DateTimeOffset now) => state.Problem switch
    {
        BeatProblem.SoundBlocked => PlayerProblem.SoundBlocked,
        BeatProblem.PlayerNotReady => PlayerProblem.PlayerNotReady,
        _ when state.IsBraked => PlayerProblem.VideosFailing,
        _ when playing is not null && state.PausedAt is null
            && now - PlayerState.Latest(state.StillSince, playing.StartedAt) >= StillLimit => PlayerProblem.NotAdvancing,
        _ => null,
    };
}
