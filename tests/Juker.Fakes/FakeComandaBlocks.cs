using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Comandas bloqueadas em memória.</summary>
public sealed class FakeComandaBlocks : IComandaBlocks
{
    public Task<Result> BlockAsync(VenueId venue, int comanda, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task UnblockAsync(VenueId venue, int comanda, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<bool> IsBlockedAsync(VenueId venue, int comanda, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<IReadOnlyList<int>> ListAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();
}
