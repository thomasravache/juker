using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Queue.Features.ListFinished;

/// <summary>Os pedidos da comanda, de todos os aparelhos dela, que acabaram nesta noite, menos os que ela mesma tirou.</summary>
internal sealed record ListFinishedQuery(GuestIdentity Guest, int Limit) : IQuery<IReadOnlyList<FinishedItem>>;
