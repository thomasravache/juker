using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Juker.Fakes;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.IntegrationTests.Playback;

/// <summary>O <see cref="FakeQueue"/>, com o histórico do que começou e acabou e com uma falha ou uma pausa quando o teste pede.</summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Nome do contrato (SPEC-0032, seção 6).")]
internal sealed class ObservedQueue(FakeQueue queue) : IQueueModule, IDisposable
{
    private readonly ConcurrentQueue<QueueItem> _started = new();
    private readonly ConcurrentQueue<(Guid RequestId, FinishReason Reason)> _finished = new();
    private int _failingStarts;
    private QueuePause? _nextFinish;

    /// <summary>Os pedidos que começaram, na ordem, uma vez cada um.</summary>
    public IReadOnlyList<Guid> Started => [.. _started.Select(item => item.RequestId).Distinct()];

    /// <summary>Os pedidos que acabaram, com o motivo.</summary>
    public IReadOnlyList<(Guid RequestId, FinishReason Reason)> Finished => [.. _finished];

    /// <summary>O próximo começo falha, como se o banco tivesse caído no meio da batida.</summary>
    public void FailNextStart() => Interlocked.Increment(ref _failingStarts);

    /// <summary>O próximo encerramento é gravado e quem o pediu fica parado até <see cref="QueuePause.Open"/>.</summary>
    public QueuePause PauseAfterNextFinish()
    {
        var pause = new QueuePause();
        Volatile.Write(ref _nextFinish, pause);
        return pause;
    }

    public Task<QueueSnapshot> GetAsync(VenueId venue, CancellationToken cancellationToken) => queue.GetAsync(venue, cancellationToken);

    public Task<Result<QueueItem>> AddAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken) =>
        queue.AddAsync(guest, mediaId, cancellationToken);

    public Task<Result> RemoveOwnAsync(GuestIdentity guest, Guid requestId, CancellationToken cancellationToken) =>
        queue.RemoveOwnAsync(guest, requestId, cancellationToken);

    public Task<IReadOnlyList<FinishedItem>> ListFinishedAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken) =>
        queue.ListFinishedAsync(guest, limit, cancellationToken);

    public Task<IReadOnlyList<MediaItem>> ListByDeviceAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken) =>
        queue.ListByDeviceAsync(guest, limit, cancellationToken);

    public Task<Result> VoteAsync(GuestIdentity guest, Guid requestId, int value, CancellationToken cancellationToken) =>
        queue.VoteAsync(guest, requestId, value, cancellationToken);

    public Task<IReadOnlyDictionary<Guid, int>> ListVotesAsync(GuestIdentity guest, CancellationToken cancellationToken) =>
        queue.ListVotesAsync(guest, cancellationToken);

    public Task<IReadOnlyList<VotesAgainst>> ListVotesAgainstAsync(VenueId venue, CancellationToken cancellationToken) =>
        queue.ListVotesAgainstAsync(venue, cancellationToken);

    public Task<Result> RemoveAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken) =>
        queue.RemoveAsync(venue, requestId, cancellationToken);

    public Task SetAcceptingRequestsAsync(VenueId venue, bool accepting, CancellationToken cancellationToken) =>
        queue.SetAcceptingRequestsAsync(venue, accepting, cancellationToken);

    public Task ClearAsync(VenueId venue, CancellationToken cancellationToken) => queue.ClearAsync(venue, cancellationToken);

    public async Task<QueueItem?> StartAsync(VenueId venue, bool houseFirst, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _failingStarts, 0) > 0)
        {
            throw new InvalidOperationException("Falha pedida pelo teste.");
        }

        var item = await queue.StartAsync(venue, houseFirst, cancellationToken);
        if (item is not null)
        {
            _started.Enqueue(item);
        }

        return item;
    }

    public async Task<bool> FinishAsync(VenueId venue, Guid requestId, FinishReason reason, CancellationToken cancellationToken)
    {
        var finished = await queue.FinishAsync(venue, requestId, reason, cancellationToken);
        if (finished)
        {
            _finished.Enqueue((requestId, reason));
            if (Interlocked.Exchange(ref _nextFinish, null) is { } pause)
            {
                await pause.PassAsync();
            }
        }

        return finished;
    }

    public Task<NightSummary> GetNightSummaryAsync(VenueId venue, DateOnly? night, CancellationToken cancellationToken) =>
        queue.GetNightSummaryAsync(venue, night, cancellationToken);

    public Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken) =>
        queue.ForgetAsync(venue, night, comanda, cancellationToken);

    public void Dispose() => queue.Dispose();
}
