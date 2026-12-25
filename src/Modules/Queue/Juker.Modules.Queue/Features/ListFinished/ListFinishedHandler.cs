using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.ListFinished;

internal sealed class ListFinishedHandler(QueueDbContext db, VenueNight venueNight)
    : IQueryHandler<ListFinishedQuery, IReadOnlyList<FinishedItem>>
{
    public async Task<Result<IReadOnlyList<FinishedItem>>> Handle(ListFinishedQuery query, CancellationToken ct)
    {
        var night = (await venueNight.NowAsync(query.Guest.Venue, ct).ConfigureAwait(false)).Night;

        // Pela noite do pedido: depois da virada o número da comanda é de outra pessoa, que não vê o que esta ouviu.
        var finished = await db.Requests
            .AsNoTracking()
            .Where(request => request.Night == night && request.FinishedAt != null)
            .Where(request => request.Comanda == query.Guest.Comanda && !request.RemovedByGuest)
            .OrderByDescending(request => request.FinishedAt)
            .ThenByDescending(request => request.Sequence)
            .Take(query.Limit)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return Result<IReadOnlyList<FinishedItem>>.Success(
            [.. finished.Select(request => new FinishedItem(
                request.Id, request.ToMedia(), request.FinishReason!.Value, request.FinishedAt!.Value))]);
    }
}
