using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Domain;

/// <summary>Uma música que um bar não quer tocar.</summary>
internal sealed class MediaBan(VenueId venueId, Guid mediaId) : ITenantScoped
{
    public VenueId VenueId { get; private set; } = venueId;

    public Guid MediaId { get; private set; } = mediaId;
}
