using Juker.Infrastructure;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.RemoveOwnRequest;

internal sealed class RemoveOwnRequestHandler(QueueDbContext db, VenueNight venueNight) : ICommandHandler<RemoveOwnRequestCommand, Guid>
{
    public Task<Result<Guid>> Handle(RemoveOwnRequestCommand command, CancellationToken ct)
    {
        var guest = command.Guest;
        return venueNight.InTurnAsync(
            guest.Venue,
            async moment =>
            {
                // O pedido dos outros "não existe": a resposta não conta a ninguém o que é de outra pessoa.
                var own = await db.Requests
                    .Where(request => request.Comanda == guest.Comanda && request.DeviceId == guest.DeviceId)
                    .SingleOrDefaultAsync(request => request.Id == command.RequestId, ct)
                    .ConfigureAwait(false);
                if (own is null)
                {
                    return Result<Guid>.Failure(RemovalErrors.RequestNotFound);
                }

                if (!own.IsWaiting(moment.Night))
                {
                    return Result<Guid>.Failure(RemovalErrors.NotWaiting);
                }

                own.RemoveByGuest(moment);
                return Result<Guid>.Success(own.Id);
            },
            ct);
    }
}
