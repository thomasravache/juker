using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Queue.Features.ListVotes;

/// <summary>Os votos da comanda nos pedidos que esperam nesta noite: o código do pedido e 1 ou -1.</summary>
internal sealed record ListVotesQuery(GuestIdentity Guest) : IQuery<IReadOnlyDictionary<Guid, int>>;
