using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.BlockComanda;

internal sealed class BlockComandaHandler(QueueDbContext db, VenueNight venueNight) : ICommandHandler<BlockComandaCommand, int>
{
    private static readonly Error ComandaOutOfRange = new("COMANDA_OUT_OF_RANGE", "Comanda inválida.", ErrorType.Validation);

    public Task<Result<int>> Handle(BlockComandaCommand command, CancellationToken ct) => venueNight.InTurnAsync(
        command.Venue,
        async moment =>
        {
            var comanda = command.Comanda;
            if (!moment.Rules.AcceptsComanda(comanda))
            {
                return Result<int>.Failure(ComandaOutOfRange);
            }

            if (!await db.IsBlockedAsync(moment.Night, comanda, ct).ConfigureAwait(false))
            {
                db.Blocks.Add(new ComandaBlock(command.Venue, comanda, moment));
            }

            // Os saldos mudam na hora, e nenhuma música sai por isso: bloqueio não é voto.
            await db.VotesInWaiting(moment.Night, comanda).ExecuteDeleteAsync(ct).ConfigureAwait(false);

            var ofComanda = db.Requests.Where(request => request.Comanda == comanda);
            var waiting = await ofComanda.Waiting(moment.Night).ToListAsync(ct).ConfigureAwait(false);
            waiting.ForEach(request => request.Finish(FinishReason.Removed, moment));
            var playing = await ofComanda.Playing().SingleOrDefaultAsync(ct).ConfigureAwait(false);
            playing?.Finish(FinishReason.Skipped, moment);
            return Result<int>.Success(waiting.Count + (playing is null ? 0 : 1));
        },
        ct);
}
