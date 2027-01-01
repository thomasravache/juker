using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Venues.Domain;

/// <summary>Um bar e as regras da noite dele.</summary>
internal sealed class Venue
{
    private Venue()
    {
    }

    public Venue(VenueId id, string slug, string name, ComandaRange comandas)
    {
        Id = id;
        Slug = slug;
        Name = name;
        Rules = new VenueRules { ComandaMin = comandas.Min, ComandaMax = comandas.Max };
    }

    public VenueId Id { get; private set; }

    public string Slug { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public VenueRules Rules { get; private set; } = null!;

    public void Apply(VenueChanges changes)
    {
        Name = changes.Name ?? Name;
        Rules = Rules with
        {
            ComandaMin = changes.Comandas?.Min ?? Rules.ComandaMin,
            ComandaMax = changes.Comandas?.Max ?? Rules.ComandaMax,
            MaxPendingPerComanda = changes.MaxPending ?? Rules.MaxPendingPerComanda,
            MaxVideoDuration = changes.MaxVideoDuration ?? Rules.MaxVideoDuration,
            RepeatWindow = changes.RepeatWindow ?? Rules.RepeatWindow,
            NightCutoff = changes.NightCutoff ?? Rules.NightCutoff,
            ExternalSearchesPerComanda = changes.ExternalSearches ?? Rules.ExternalSearchesPerComanda,
            VotesToRemove = changes.VotesToRemove ?? Rules.VotesToRemove,
            Karaoke = changes.Karaoke ?? Rules.Karaoke,
            Genres = changes.Genres ?? Rules.Genres,
            ExternalSongsOfAnyGenre = changes.ExternalSongsOfAnyGenre ?? Rules.ExternalSongsOfAnyGenre,
        };
    }
}
