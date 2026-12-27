namespace Juker.Modules.Queue.Contracts;

/// <summary>O que se pediu e o que tocou numa noite do bar, só em totais: nada diz o que uma comanda pediu.</summary>
public sealed record NightSummary
{
    public required DateOnly Night { get; init; }

    /// <summary>A noite mais antiga que dá para ver.</summary>
    public required DateOnly FirstNight { get; init; }

    /// <summary>A noite atual.</summary>
    public required DateOnly LastNight { get; init; }

    public required int ComandasRequesting { get; init; }

    public required int Requests { get; init; }

    public required int Played { get; init; }

    public required int Skipped { get; init; }

    public required int RemovedByVenue { get; init; }

    public required int Failed { get; init; }

    public required int HouseSongs { get; init; }

    /// <summary>O maior intervalo sem música; zero quando não houve.</summary>
    public required TimeSpan LongestSilence { get; init; }

    public required TimeSpan TotalSilence { get; init; }

    /// <summary>O tempo a mais das músicas que pararam no meio.</summary>
    public required TimeSpan StalledTime { get; init; }

    /// <summary>As mais pedidas, até 10.</summary>
    public required IReadOnlyList<RequestedSong> TopSongs { get; init; }
}
