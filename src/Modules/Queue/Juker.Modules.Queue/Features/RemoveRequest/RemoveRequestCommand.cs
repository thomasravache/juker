using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.RemoveRequest;

/// <summary>O gerente tira qualquer pedido do bar que ainda espera. Devolve o código dele.</summary>
internal sealed record RemoveRequestCommand(VenueId Venue, Guid RequestId) : ICommand<Guid>;
