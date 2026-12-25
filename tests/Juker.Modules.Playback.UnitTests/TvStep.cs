using System.Globalization;
using Juker.Modules.Playback.Domain;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>Um passo da noite: quanto tempo depois do anterior a TV bate e o que ela conta.</summary>
internal sealed record TvStep(int Seconds, TvAction Action, double Played, BeatFailure Failure, BeatProblem? Problem)
{
    /// <summary>A batida do passo, com a música que toca agora e a batida de antes.</summary>
    public Beat ToBeat(Guid? playing, Beat? previous) => Action switch
    {
        TvAction.Repeat when previous is not null => previous,
        TvAction.Reload or TvAction.Repeat => New(null, BeatState.Idle),
        TvAction.Stranger => New(new Guid(1, 0, 3, new byte[8]), BeatState.Ended),
        TvAction.Loading => New(playing, BeatState.Loading),
        TvAction.Playing => New(playing, BeatState.Playing),
        TvAction.Paused => New(playing, BeatState.Paused),
        TvAction.Ended => New(playing, BeatState.Ended),
        _ => New(playing, BeatState.Failed) with { Failure = Failure },
    };

    public override string ToString()
    {
        var failure = Action == TvAction.Failed ? $" {Failure}" : "";
        return string.Create(CultureInfo.InvariantCulture, $"+{Seconds}s {Action}{failure} {Played}{(Problem is null ? "" : $" {Problem}")}");
    }

    private Beat New(Guid? playing, BeatState state) => new()
    {
        Playing = playing,
        State = state,
        Position = TimeSpan.FromSeconds(Played),
        Played = TimeSpan.FromSeconds(Played),
        Problem = Problem,
    };
}
