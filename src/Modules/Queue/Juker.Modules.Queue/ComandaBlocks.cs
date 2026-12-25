#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0018): lança NotImplementedException até a implementação
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue;

/// <summary>O <see cref="IComandaBlocks"/> do painel e da entrada do cliente.</summary>
internal sealed class ComandaBlocks : IComandaBlocks
{
    public Task<Result> BlockAsync(VenueId venue, int comanda, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task UnblockAsync(VenueId venue, int comanda, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<bool> IsBlockedAsync(VenueId venue, int comanda, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<IReadOnlyList<int>> ListAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();
}
