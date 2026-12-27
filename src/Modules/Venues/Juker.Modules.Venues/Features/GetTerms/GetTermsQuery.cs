using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.GetTerms;

/// <summary>Os termos em vigor e o aceite do bar da requisição para eles.</summary>
internal sealed record GetTermsQuery : IQuery<VenueTerms>;
