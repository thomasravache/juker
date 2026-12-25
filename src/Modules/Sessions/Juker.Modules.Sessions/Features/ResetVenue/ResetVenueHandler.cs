using Juker.Infrastructure;
using Juker.Modules.Sessions.Domain;
using Juker.Modules.Sessions.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Sessions.Features.ResetVenue;

internal sealed class ResetVenueHandler(SessionsDbContext db) : ICommandHandler<ResetVenueCommand, int>
{
    public async Task<Result<int>> Handle(ResetVenueCommand command, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // Com a vez do bar, toda entrada conferida com o segredo antigo já está no banco ou vai ser conferida de novo.
            await db.WaitForTurnAsync(command.Venue, ct).ConfigureAwait(false);
            if (await db.Secrets.SingleOrDefaultAsync(ct).ConfigureAwait(false) is { } secret)
            {
                secret.Renew();
            }
            else
            {
                db.Secrets.Add(new VenueSecret(command.Venue));
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            var ended = await db.Entries.EndSessionsAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return Result<int>.Success(ended);
        }
    }
}
