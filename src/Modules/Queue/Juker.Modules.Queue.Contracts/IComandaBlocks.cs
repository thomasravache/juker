using Juker.SharedKernel;

namespace Juker.Modules.Queue.Contracts;

/// <summary>Comandas impedidas de pedir até a virada da noite.</summary>
public interface IComandaBlocks
{
    /// <summary>Bloqueia, tira os pedidos que esperam e pula a música dela se estiver tocando.</summary>
    Task<Result> BlockAsync(VenueId venue, int comanda, CancellationToken cancellationToken);

    /// <summary>Devolve o direito de pedir; os pedidos tirados não voltam.</summary>
    Task UnblockAsync(VenueId venue, int comanda, CancellationToken cancellationToken);

    Task<bool> IsBlockedAsync(VenueId venue, int comanda, CancellationToken cancellationToken);

    /// <summary>As comandas bloqueadas nesta noite, em ordem crescente.</summary>
    Task<IReadOnlyList<int>> ListAsync(VenueId venue, CancellationToken cancellationToken);
}
