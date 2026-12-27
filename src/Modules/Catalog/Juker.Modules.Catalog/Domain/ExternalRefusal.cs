using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Domain;

/// <summary>O bar que não aceita músicas de fora do catálogo. Sem a linha, ele aceita.</summary>
internal sealed class ExternalRefusal(VenueId venueId) : ITenantScoped
{
    public VenueId VenueId { get; private set; } = venueId;
}
