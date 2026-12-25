using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Features.ResetVenue;

/// <summary>Troca o segredo do bar e encerra todas as sessões dele. Devolve quantas estavam abertas.</summary>
internal sealed record ResetVenueCommand(VenueId Venue) : ICommand<int>;
