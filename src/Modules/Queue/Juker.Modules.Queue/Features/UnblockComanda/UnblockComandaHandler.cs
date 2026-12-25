using Juker.Infrastructure;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.UnblockComanda;

internal sealed class UnblockComandaHandler(QueueDbContext db, VenueNight venueNight) : ICommandHandler<UnblockComandaCommand, bool>
{
    public Task<Result<bool>> Handle(UnblockComandaCommand command, CancellationToken ct) => venueNight.InTurnAsync(
        command.Venue,
        async moment =>
        {
            var removed = await db.Blocks
                .Where(block => block.Night == moment.Night && block.Comanda == command.Comanda)
                .ExecuteDeleteAsync(ct)
                .ConfigureAwait(false);
            return Result<bool>.Success(removed > 0);
        },
        ct);
}
