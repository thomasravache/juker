using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Playback.Domain;

/// <summary>A regra da batida e a dos controles do bar.</summary>
public static class PlayerRule
{
    private static readonly TimeSpan OldSongSilence = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan MinSongTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ProofTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PlayedTime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    /// <param name="beat">O que a TV contou.</param>
    /// <param name="playing">A música atual, segundo a fila.</param>
    /// <param name="state">O que ficou guardado da batida anterior.</param>
    /// <param name="rules">As regras do bar, que dizem quando a noite vira.</param>
    /// <param name="now">A hora da batida.</param>
    public static PlayerDecision Decide(Beat beat, QueueItem? playing, PlayerState state, VenueRules rules, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(beat);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(rules);

        var seen = See(beat, state.At(now, rules), now);
        if (playing is null)
        {
            return Next(finish: null, seen, now);
        }

        if (IsLeftover(playing, state, rules, now))
        {
            return Next(FinishReason.Skipped, seen, now);
        }

        // TV que recarregou ou aviso repetido: o que ela conta não é da música atual.
        if (beat.Playing != playing.RequestId)
        {
            return Keep(seen);
        }

        return beat.State switch
        {
            BeatState.Playing when beat.Played >= ProofTime => Prove(playing, MoveTo(beat.Position, playing, seen, now)),
            BeatState.Playing or BeatState.Paused => Keep(MoveTo(beat.Position, playing, seen, now)),
            BeatState.Ended when now - playing.StartedAt < MinSongTime => Keep(seen) with { EndIgnored = true },
            BeatState.Ended => Next(FinishReason.Played, seen, now),
            BeatState.Failed when beat.Played >= PlayedTime => Next(FinishReason.Played, seen, now),
            BeatState.Failed => Next(FinishReason.Failed, Fail(beat.Failure, playing, seen, now), now),
            _ => Keep(seen),
        };
    }

    /// <summary>Pausa ou continua. Pausar de novo na mesma noite mantém a primeira hora.</summary>
    public static PlayerState SetPaused(PlayerState state, bool paused, VenueRules rules, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(rules);

        var current = state.At(now, rules);
        return (paused, current.PausedAt) switch
        {
            (true, null) => current with { PausedAt = now },
            (false, not null) => current with { PausedAt = null, StillSince = now },
            _ => current,
        };
    }

    /// <summary>O gerente pula a música atual: sai da pausa e, com a TV no ar e pronta, a próxima começa na hora.</summary>
    internal static PlayerDecision Skip(PlayerState state, DateTimeOffset now)
    {
        var next = Next(FinishReason.Skipped, state with { PausedAt = null }, now);
        return next with { StartNext = next.StartNext && state.IsOnline(now) };
    }

    /// <summary>Outra TV chegou: o problema da anterior é esquecido e o resto continua.</summary>
    internal static PlayerState ChangeTv(PlayerState state, DateTimeOffset now) =>
        state.Problem is null ? state : state with { Problem = null, StillSince = now };

    // Guarda a hora e o problema. A volta da TV e o fim do problema recomeçam a conta da posição parada.
    private static PlayerState See(Beat beat, PlayerState state, DateTimeOffset now)
    {
        var isBack = !state.IsOnline(now) || (state.Problem is not null && beat.Problem is null);
        return state with { LastSeenAt = now, Problem = beat.Problem, StillSince = isBack ? now : state.StillSince };
    }

    // Se a música ficou de uma noite anterior, com a TV desligada. Com a TV falando na virada, ela toca até o fim.
    private static bool IsLeftover(QueueItem playing, PlayerState state, VenueRules rules, DateTimeOffset now) =>
        (state.LastSeenAt is null || now - state.LastSeenAt > OldSongSilence)
        && playing.StartedAt is { } startedAt
        && rules.NightOf(startedAt) < rules.NightOf(now);

    private static PlayerState MoveTo(TimeSpan position, QueueItem playing, PlayerState state, DateTimeOffset now) => state with
    {
        PositionOf = playing.RequestId,
        Position = position,
        StillSince = position == state.PositionIn(playing.RequestId) ? state.StillSince : now,
    };

    // A música tocou: solta o freio, e os recusados antes dela têm mesmo defeito, menos se um deles é ela.
    private static PlayerDecision Prove(QueueItem playing, PlayerState state) =>
        Keep(state with { Failures = 0, Suspects = [], RetryAt = null }) with
        {
            Unplayable = [.. state.Suspects.Where(suspect => suspect != playing.Media.MediaId)],
        };

    private static PlayerState Fail(BeatFailure? failure, QueueItem playing, PlayerState state, DateTimeOffset now)
    {
        var failed = state with { Failures = state.Failures + 1 };
        if (failed.IsBraked)
        {
            // Tantas seguidas são defeito da rede, da conta ou do endereço, e não dos vídeos.
            return failed with { Suspects = [], RetryAt = now + RetryDelay };
        }

        return failure == BeatFailure.Unavailable && !state.Suspects.Contains(playing.Media.MediaId)
            ? failed with { Suspects = [.. state.Suspects, playing.Media.MediaId] }
            : failed;
    }

    private static PlayerDecision Keep(PlayerState state) => new() { State = state };

    private static PlayerDecision Next(FinishReason? finish, PlayerState state, DateTimeOffset now) => new()
    {
        Finish = finish,
        StartNext = state.CanStart(now),
        HouseFirst = state.IsBraked,
        State = state,
    };
}
