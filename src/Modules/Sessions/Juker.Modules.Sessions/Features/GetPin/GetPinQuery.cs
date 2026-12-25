using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Features.GetPin;

/// <summary>O código e o passe que a TV do bar mostra agora.</summary>
internal sealed record GetPinQuery(VenueId Venue) : IQuery<VenuePin>;
