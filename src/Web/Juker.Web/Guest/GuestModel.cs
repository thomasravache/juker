using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Web.Guest;

/// <summary>O bar num instante, para um aparelho que entrou: o que as telas de dentro têm em comum (SPEC-0024).</summary>
public sealed record GuestModel
{
    /// <summary>O bar do endereço.</summary>
    public required VenueInfo Venue { get; init; }

    /// <summary>A comanda e o aparelho, sempre da sessão.</summary>
    public required GuestIdentity Guest { get; init; }

    /// <summary>O limite de músicas esperando, o fuso das horas, se o bar tem karaokê e os gêneros que ele toca.</summary>
    public required VenueRules Rules { get; init; }

    /// <summary>Se a comanda só assiste nesta noite.</summary>
    public required bool IsBlocked { get; init; }

    public required PlayerStatus Player { get; init; }

    public required QueueSnapshot Queue { get; init; }
}
