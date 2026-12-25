using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Queue.Features.RemoveOwnRequest;

/// <summary>O cliente tira um pedido que fez por este aparelho. Devolve o código dele.</summary>
internal sealed record RemoveOwnRequestCommand(GuestIdentity Guest, Guid RequestId) : ICommand<Guid>;
