using Juker.Infrastructure;
using Juker.Modules.Venues.Cli;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.SaveVenue;

internal sealed class SaveVenueHandler(VenuesDbContext db, IIdGenerator ids) : ICommandHandler<SaveVenueCommand, SavedVenue>
{
    private static readonly Error Incomplete =
        new("VENUE_INCOMPLETE", "Para criar o bar, informe --name e --comandas.", ErrorType.Validation);

    public async Task<Result<SavedVenue>> Handle(SaveVenueCommand command, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForOtherCommandsAsync(ct).ConfigureAwait(false);

            var changes = command.Changes;
            var outcome = changes == VenueChanges.None ? VenueOutcome.Shown : VenueOutcome.Changed;
            var venue = await db.Venues.SingleOrDefaultAsync(venue => venue.Slug == command.Slug, ct).ConfigureAwait(false);
            if (venue is null)
            {
                if (changes is not { Name: { } name, Comandas: { } comandas })
                {
                    return Result<SavedVenue>.Failure(Incomplete);
                }

                outcome = VenueOutcome.Created;
                venue = new Venue(new VenueId(ids.NewId()), command.Slug, name, comandas);
                db.Venues.Add(venue);
            }

            venue.Apply(changes);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return Result<SavedVenue>.Success(new SavedVenue(outcome, new VenueInfo(venue.Id, venue.Slug, venue.Name), venue.Rules));
        }
    }
}
