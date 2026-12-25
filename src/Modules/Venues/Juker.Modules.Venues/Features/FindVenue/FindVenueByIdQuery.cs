using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Venues.Features.FindVenue;

/// <summary>O bar deste ID; nulo se não existe.</summary>
internal sealed record FindVenueByIdQuery(VenueId Venue) : IQuery<VenueInfo?>;
