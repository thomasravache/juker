using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.FindVenue;

/// <summary>O bar deste endereço, escrito com maiúscula ou não; nulo se não existe.</summary>
internal sealed record FindVenueBySlugQuery(string Slug) : IQuery<VenueInfo?>;
