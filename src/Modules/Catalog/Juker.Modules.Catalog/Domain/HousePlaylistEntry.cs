using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Domain;

/// <summary>Uma música da playlist da casa de um bar.</summary>
internal sealed class HousePlaylistEntry(VenueId venueId, Guid mediaId, int position) : ITenantScoped
{
    public VenueId VenueId { get; private set; } = venueId;

    public Guid MediaId { get; private set; } = mediaId;

    /// <summary>O lugar dela, na ordem do arquivo.</summary>
    public int Position { get; private set; } = position;
}
