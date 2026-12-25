using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.SetAcceptingRequests;

/// <summary>Para ou volta a receber pedidos nesta noite. Devolve como ficou.</summary>
internal sealed record SetAcceptingRequestsCommand(VenueId Venue, bool Accepting) : ICommand<bool>;
