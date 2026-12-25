using System.Diagnostics.CodeAnalysis;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Fila em memória, por ordem de chegada (a ordem justa é da SPEC-0018).</summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Nome do contrato (SPEC-0032, seção 6).")]
public sealed class FakeQueue : IQueueModule
{
    public Task<QueueSnapshot> GetAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result<QueueItem>> AddAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result> RemoveOwnAsync(GuestIdentity guest, Guid requestId, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<IReadOnlyList<FinishedItem>> ListFinishedAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result> RemoveAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task SetAcceptingRequestsAsync(VenueId venue, bool accepting, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task ClearAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<QueueItem?> StartAsync(VenueId venue, bool houseFirst, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<bool> FinishAsync(VenueId venue, Guid requestId, FinishReason reason, CancellationToken cancellationToken) => throw new NotImplementedException();
}
