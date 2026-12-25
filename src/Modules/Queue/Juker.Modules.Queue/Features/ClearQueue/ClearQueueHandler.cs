using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.ClearQueue;

internal sealed class ClearQueueHandler(QueueDbContext db, VenueNight venueNight) : ICommandHandler<ClearQueueCommand, int>
{
    public Task<Result<int>> Handle(ClearQueueCommand command, CancellationToken ct) => venueNight.InTurnAsync(
        command.Venue,
        async moment =>
        {
            var waiting = await db.Requests.Waiting(moment.Night).ToListAsync(ct).ConfigureAwait(false);
            waiting.ForEach(request => request.Finish(FinishReason.Removed, moment));
            return Result<int>.Success(waiting.Count);
        },
        ct);
}
