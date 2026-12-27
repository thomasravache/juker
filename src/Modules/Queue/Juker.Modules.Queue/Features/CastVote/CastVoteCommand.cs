using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Queue.Features.CastVote;

/// <summary>Vota num pedido de outra comanda. Devolve o saldo com que o pedido saiu da fila, ou nulo se ele ainda espera.</summary>
/// <param name="Value">1 a favor, -1 contra, 0 tira o voto.</param>
internal sealed record CastVoteCommand(GuestIdentity Guest, Guid RequestId, int Value) : ICommand<int?>;
