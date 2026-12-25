using Juker.SharedKernel;

namespace Juker.Modules.Queue.Domain;

/// <summary>O bar parou de receber pedidos nesta noite. Uma linha por bar: a pausa nova toma o lugar da antiga.</summary>
internal sealed class RequestPause : ITenantScoped
{
    private RequestPause()
    {
    }

    public RequestPause(VenueId venueId, DateOnly night)
    {
        VenueId = venueId;
        Night = night;
    }

    public VenueId VenueId { get; private set; }

    public DateOnly Night { get; private set; }

    public void MoveTo(DateOnly night) => Night = night;
}
