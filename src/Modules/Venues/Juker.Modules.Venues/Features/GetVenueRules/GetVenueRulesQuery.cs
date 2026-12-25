using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Venues.Features.GetVenueRules;

/// <summary>As regras da noite em vigor no bar.</summary>
internal sealed record GetVenueRulesQuery(VenueId Venue) : IQuery<VenueRules>;
