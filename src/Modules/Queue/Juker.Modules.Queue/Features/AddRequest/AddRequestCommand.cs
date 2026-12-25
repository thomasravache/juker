using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Queue.Features.AddRequest;

/// <summary>Pedir uma música para a comanda. Devolve o pedido, ou o que a comanda já tinha da mesma música.</summary>
internal sealed record AddRequestCommand(GuestIdentity Guest, Guid MediaId) : ICommand<QueueItem>;
