using Juker.Infrastructure;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.ForgetComanda;

internal sealed class ForgetComandaHandler(QueueDbContext db, VenueNight venueNight) : ICommandHandler<ForgetComandaCommand, int>
{
    // Na vez do bar: a música que toca pode ser dela, de uma noite que já acabou, e a TV pode encerrá-la neste instante.
    public Task<Result<int>> Handle(ForgetComandaCommand command, CancellationToken ct) => venueNight.InTurnAsync(
        command.Venue,
        async _ =>
        {
            await db.Blocks
                .Where(block => block.Night == command.Night && block.Comanda == command.Comanda)
                .ExecuteDeleteAsync(ct)
                .ConfigureAwait(false);
            // Os que ela deu. Os que os outros deram nos pedidos dela saem com os pedidos.
            await db.Votes
                .Where(vote => vote.Night == command.Night && vote.Comanda == command.Comanda)
                .ExecuteDeleteAsync(ct)
                .ConfigureAwait(false);

            return Result<int>.Success(await db.Requests
                .Where(request => request.Night == command.Night && request.Comanda == command.Comanda)
                .ExecuteDeleteAsync(ct)
                .ConfigureAwait(false));
        },
        ct);
}
