using Juker.SharedKernel;

namespace Juker.Modules.Queue.Domain;

/// <summary>Uma comanda impedida de pedir numa noite.</summary>
internal sealed class ComandaBlock : ITenantScoped
{
    private ComandaBlock()
    {
    }

    public ComandaBlock(VenueId venueId, int comanda, NightMoment moment)
    {
        VenueId = venueId;
        Night = moment.Night;
        Comanda = comanda;
        CreatedAt = moment.Now;
    }

    public VenueId VenueId { get; private set; }

    public DateOnly Night { get; private set; }

    public int Comanda { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
