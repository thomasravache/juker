using Juker.Infrastructure;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.FinishCurrent;

internal sealed class FinishCurrentHandler(QueueDbContext db, VenueNight venueNight) : ICommandHandler<FinishCurrentCommand, bool>
{
    public Task<Result<bool>> Handle(FinishCurrentCommand command, CancellationToken ct) => venueNight.InTurnAsync(
        command.Venue,
        async moment =>
        {
            var playing = await db.Requests
                .Playing()
                .SingleOrDefaultAsync(request => request.Id == command.RequestId, ct)
                .ConfigureAwait(false);
            playing?.Finish(command.Reason, moment);
            return Result<bool>.Success(playing is not null);
        },
        ct);
}
