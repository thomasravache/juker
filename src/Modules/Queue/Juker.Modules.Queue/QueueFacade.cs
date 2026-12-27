using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Features.AddRequest;
using Juker.Modules.Queue.Features.CastVote;
using Juker.Modules.Queue.Features.ClearQueue;
using Juker.Modules.Queue.Features.FinishCurrent;
using Juker.Modules.Queue.Features.ForgetComanda;
using Juker.Modules.Queue.Features.GetNightSummary;
using Juker.Modules.Queue.Features.GetQueue;
using Juker.Modules.Queue.Features.ListByDevice;
using Juker.Modules.Queue.Features.ListFinished;
using Juker.Modules.Queue.Features.ListVotes;
using Juker.Modules.Queue.Features.ListVotesAgainst;
using Juker.Modules.Queue.Features.RemoveOwnRequest;
using Juker.Modules.Queue.Features.RemoveRequest;
using Juker.Modules.Queue.Features.SetAcceptingRequests;
using Juker.Modules.Queue.Features.StartNext;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue;

/// <summary>O <see cref="IQueueModule"/> das telas, da TV e do painel.</summary>
internal sealed class QueueFacade(
    TenantScope tenant,
    IQueryHandler<GetQueueQuery, QueueSnapshot> get,
    ICommandHandler<AddRequestCommand, QueueItem> add,
    ICommandHandler<RemoveOwnRequestCommand, Guid> removeOwn,
    IQueryHandler<ListFinishedQuery, IReadOnlyList<FinishedItem>> listFinished,
    IQueryHandler<ListByDeviceQuery, IReadOnlyList<MediaItem>> listByDevice,
    ICommandHandler<CastVoteCommand, int?> castVote,
    IQueryHandler<ListVotesQuery, IReadOnlyDictionary<Guid, int>> listVotes,
    IQueryHandler<ListVotesAgainstQuery, IReadOnlyList<VotesAgainst>> listVotesAgainst,
    ICommandHandler<RemoveRequestCommand, Guid> remove,
    ICommandHandler<SetAcceptingRequestsCommand, bool> setAccepting,
    ICommandHandler<ClearQueueCommand, int> clear,
    ICommandHandler<StartNextCommand, QueueItem?> start,
    ICommandHandler<FinishCurrentCommand, bool> finish,
    IQueryHandler<GetNightSummaryQuery, NightSummary> getSummary,
    ICommandHandler<ForgetComandaCommand, int> forget) : IQueueModule
{
    public async Task<QueueSnapshot> GetAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await get.Handle(new GetQueueQuery(venue), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task<Result<QueueItem>> AddAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return add.Handle(new AddRequestCommand(guest, mediaId), cancellationToken);
    }

    public Task<Result> RemoveOwnAsync(GuestIdentity guest, Guid requestId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return removeOwn.Handle(new RemoveOwnRequestCommand(guest, requestId), cancellationToken).WithoutValueAsync();
    }

    public async Task<IReadOnlyList<FinishedItem>> ListFinishedAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return (await listFinished.Handle(new ListFinishedQuery(guest, limit), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<IReadOnlyList<MediaItem>> ListByDeviceAsync(GuestIdentity guest, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return (await listByDevice.Handle(new ListByDeviceQuery(guest, limit), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task<Result> VoteAsync(GuestIdentity guest, Guid requestId, int value, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return castVote.Handle(new CastVoteCommand(guest, requestId, value), cancellationToken).WithoutValueAsync();
    }

    public async Task<IReadOnlyDictionary<Guid, int>> ListVotesAsync(GuestIdentity guest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return (await listVotes.Handle(new ListVotesQuery(guest), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<IReadOnlyList<VotesAgainst>> ListVotesAgainstAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await listVotesAgainst.Handle(new ListVotesAgainstQuery(venue), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task<Result> RemoveAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return remove.Handle(new RemoveRequestCommand(venue, requestId), cancellationToken).WithoutValueAsync();
    }

    public Task SetAcceptingRequestsAsync(VenueId venue, bool accepting, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return setAccepting.Handle(new SetAcceptingRequestsCommand(venue, accepting), cancellationToken);
    }

    public Task ClearAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return clear.Handle(new ClearQueueCommand(venue), cancellationToken);
    }

    public async Task<QueueItem?> StartAsync(VenueId venue, bool houseFirst, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await start.Handle(new StartNextCommand(venue, houseFirst), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<bool> FinishAsync(VenueId venue, Guid requestId, FinishReason reason, CancellationToken cancellationToken)
    {
        // Só os fins de quem tocou: tirar da fila é outra operação.
        if (reason is not (FinishReason.Played or FinishReason.Skipped or FinishReason.Failed))
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "A música que toca acaba tocada, pulada ou com falha.");
        }

        tenant.Use(venue);
        return (await finish.Handle(new FinishCurrentCommand(venue, requestId, reason), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<NightSummary> GetNightSummaryAsync(VenueId venue, DateOnly? night, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await getSummary.Handle(new GetNightSummaryQuery(venue, night), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<int> ForgetAsync(VenueId venue, DateOnly night, int comanda, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await forget.Handle(new ForgetComandaCommand(venue, night, comanda), cancellationToken).ConfigureAwait(false)).Value;
    }
}
