using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Contracts;

/// <summary>Fila justa: única fonte da verdade sobre o que toca e o que vem depois.</summary>
public interface IQueueModule
{
    Task<QueueSnapshot> GetAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>Pede uma música. Repetir um pedido da própria comanda que ainda espera devolve o mesmo pedido.</summary>
    Task<Result<QueueItem>> AddAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken);

    /// <summary>O cliente tira um pedido feito por este aparelho que ainda espera.</summary>
    Task<Result> RemoveOwnAsync(GuestIdentity guest, Guid requestId, CancellationToken cancellationToken);

    /// <summary>Os últimos pedidos da comanda que acabaram nesta noite, o mais novo primeiro (menos os que ela mesma tirou).</summary>
    Task<IReadOnlyList<FinishedItem>> ListFinishedAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken);

    /// <summary>As músicas que este aparelho pediu neste bar nos últimos 30 dias, uma vez cada, a pedida por último primeiro.</summary>
    Task<IReadOnlyList<MediaItem>> ListByDeviceAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken);

    /// <summary>Vota num pedido de outra comanda que espera. Vale o último voto da comanda, de qualquer aparelho dela.</summary>
    /// <param name="value">1 a favor, -1 contra, 0 tira o voto.</param>
    Task<Result> VoteAsync(GuestIdentity guest, Guid requestId, int value, CancellationToken cancellationToken);

    /// <summary>Os votos desta comanda nos pedidos que esperam nesta noite: RequestId → 1 ou -1.</summary>
    Task<IReadOnlyDictionary<Guid, int>> ListVotesAsync(GuestIdentity guest, CancellationToken cancellationToken);

    /// <summary>
    /// Para a equipe, só desta noite: os pedidos que esperam com voto contra, na ordem da fila; depois os 5 últimos que saíram
    /// pelos votos, o mais novo primeiro.
    /// </summary>
    Task<IReadOnlyList<VotesAgainst>> ListVotesAgainstAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>O gerente tira qualquer pedido que ainda espera.</summary>
    Task<Result> RemoveAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken);

    /// <summary>Para ou volta a receber pedidos. Vale até a virada da noite.</summary>
    Task SetAcceptingRequestsAsync(VenueId venue, bool accepting, CancellationToken cancellationToken);

    /// <summary>Tira todos os pedidos que esperam. A que toca continua.</summary>
    Task ClearAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>
    /// Se nada toca, começa a próxima: o primeiro pedido da ordem justa ou, sem pedidos, uma da playlist da casa.
    /// Com houseFirst, a da casa vem antes dos pedidos. Devolve a que está tocando.
    /// </summary>
    Task<QueueItem?> StartAsync(VenueId venue, bool houseFirst, CancellationToken cancellationToken);

    /// <summary>Encerra a que toca. Se requestId não é ela, nada muda e devolve falso.</summary>
    Task<bool> FinishAsync(VenueId venue, Guid requestId, FinishReason reason, CancellationToken cancellationToken);

    /// <summary>
    /// O resumo de uma noite; nula é a noite em que ele abre: de manhã, até as 12:00, a que acabou, e no resto do dia a atual. Noite
    /// sem nada, ou fora da faixa, vem com tudo zero.
    /// </summary>
    Task<NightSummary> GetNightSummaryAsync(VenueId venue, DateOnly? night, CancellationToken cancellationToken);

    /// <summary>Apaga os pedidos e o bloqueio da comanda naquela noite; devolve quantos pedidos apagou.</summary>
    Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken);
}
