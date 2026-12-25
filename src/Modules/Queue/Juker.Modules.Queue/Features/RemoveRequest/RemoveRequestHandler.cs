using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.RemoveRequest;

internal sealed class RemoveRequestHandler(QueueDbContext db, VenueNight venueNight) : ICommandHandler<RemoveRequestCommand, Guid>
{
    public Task<Result<Guid>> Handle(RemoveRequestCommand command, CancellationToken ct) => venueNight.InTurnAsync(
        command.Venue,
        async moment =>
        {
            var request = await db.Requests.SingleOrDefaultAsync(saved => saved.Id == command.RequestId, ct).ConfigureAwait(false);
            if (request is null)
            {
                return Result<Guid>.Failure(RemovalErrors.RequestNotFound);
            }

            if (!request.IsWaiting(moment.Night))
            {
                return Result<Guid>.Failure(RemovalErrors.NotWaiting);
            }

            request.Finish(FinishReason.Removed, moment);
            return Result<Guid>.Success(request.Id);
        },
        ct);
}
