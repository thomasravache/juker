using Juker.Infrastructure;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.SetAcceptingRequests;

internal sealed class SetAcceptingRequestsHandler(QueueDbContext db, VenueNight venueNight)
    : ICommandHandler<SetAcceptingRequestsCommand, bool>
{
    public Task<Result<bool>> Handle(SetAcceptingRequestsCommand command, CancellationToken ct) => venueNight.InTurnAsync(
        command.Venue,
        async moment =>
        {
            var pause = await db.Pauses.SingleOrDefaultAsync(ct).ConfigureAwait(false);
            switch (command.Accepting, pause)
            {
                case (true, not null):
                    db.Pauses.Remove(pause);
                    break;
                case (false, null):
                    db.Pauses.Add(new RequestPause(command.Venue, moment.Night));
                    break;
                case (false, not null):
                    pause.MoveTo(moment.Night);
                    break;
            }

            return Result<bool>.Success(command.Accepting);
        },
        ct);
}
