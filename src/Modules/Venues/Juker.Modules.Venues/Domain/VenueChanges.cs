namespace Juker.Modules.Venues.Domain;

/// <summary>O que foi informado para mudar num bar; nulo é o que fica como está.</summary>
internal sealed record VenueChanges
{
    public static readonly VenueChanges None = new();

    public string? Name { get; init; }

    public ComandaRange? Comandas { get; init; }

    public int? MaxPending { get; init; }

    public TimeSpan? MaxVideoDuration { get; init; }

    public TimeSpan? RepeatWindow { get; init; }

    public TimeOnly? NightCutoff { get; init; }

    public int? ExternalSearches { get; init; }

    public int? VotesToRemove { get; init; }

    public bool? Karaoke { get; init; }
}
