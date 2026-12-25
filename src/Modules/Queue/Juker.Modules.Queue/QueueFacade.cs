#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0018): lança NotImplementedException até a implementação
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue;

/// <summary>O <see cref="IQueueModule"/> das telas, da TV e do painel.</summary>
internal sealed class QueueFacade : IQueueModule
{
    public Task<QueueSnapshot> GetAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result<QueueItem>> AddAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<Result> RemoveOwnAsync(GuestIdentity guest, Guid requestId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<FinishedItem>> ListFinishedAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<Result> RemoveAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task SetAcceptingRequestsAsync(VenueId venue, bool accepting, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task ClearAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<QueueItem?> StartAsync(VenueId venue, bool houseFirst, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<bool> FinishAsync(VenueId venue, Guid requestId, FinishReason reason, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
