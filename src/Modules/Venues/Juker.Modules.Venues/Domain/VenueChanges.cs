using Juker.Modules.Venues.Contracts;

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

    /// <summary>Nenhum gênero também é mudança: o bar volta a tocar de tudo.</summary>
    public Genres? Genres { get; init; }

    public bool? ExternalSongsOfAnyGenre { get; init; }
}
