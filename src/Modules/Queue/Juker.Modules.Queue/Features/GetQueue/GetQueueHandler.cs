using System.Data;
using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.GetQueue;

internal sealed class GetQueueHandler(QueueDbContext db, VenueNight venueNight) : IQueryHandler<GetQueueQuery, QueueSnapshot>
{
    private const int MaxNext = 200;

    public async Task<Result<QueueSnapshot>> Handle(GetQueueQuery query, CancellationToken ct)
    {
        var night = (await venueNight.NowAsync(query.Venue, ct).ConfigureAwait(false)).Night;

        // Todas as consultas leem o mesmo retrato do banco: a música que começa no meio não aparece em dois lugares nem some.
        var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var requests = db.Requests.AsNoTracking();
            var playing = await requests.Playing().WithScores(db).SingleOrDefaultAsync(ct).ConfigureAwait(false);
            var waiting = await requests.Waiting(night).WithScores(db).ToListAsync(ct).ConfigureAwait(false);
            var starts = await requests.FairStarts(night).ToListAsync(ct).ConfigureAwait(false);
            var paused = await db.IsPausedAsync(night, ct).ConfigureAwait(false);

            return Result<QueueSnapshot>.Success(new QueueSnapshot(
                playing?.Request.ToPlayingItem(playing.Score), [.. WaitingLine.ToItems(starts, waiting).Take(MaxNext)], !paused));
        }
    }
}
