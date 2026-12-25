using Juker.Infrastructure;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Features.ListStaff;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.SaveStaff;

internal sealed class SaveStaffHandler(VenuesDbContext db, IIdGenerator ids, IPasswordHasher<StaffMember> hasher)
    : ICommandHandler<SaveStaffCommand, SavedStaff>
{
    private static readonly Error OtherVenue = new("STAFF_OTHER_VENUE", "Esse usuário já é de outro bar.", ErrorType.Conflict);

    private static readonly Error NameMissing =
        new("STAFF_NAME_MISSING", "Esse usuário ainda não existe. Para criar, informe --name.", ErrorType.Validation);

    public async Task<Result<SavedStaff>> Handle(SaveStaffCommand command, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForOtherCommandsAsync(ct).ConfigureAwait(false);

            var outcome = StaffOutcome.PasswordChanged;
            var person = await db.StaffOfAllVenues.SingleOrDefaultAsync(person => person.UserName == command.UserName, ct)
                .ConfigureAwait(false);
            if (person is null)
            {
                if (command.Name is null)
                {
                    return Result<SavedStaff>.Failure(NameMissing);
                }

                outcome = StaffOutcome.Created;
                person = new StaffMember(ids.NewId(), command.Venue, command.UserName, command.Name);
                db.Staff.Add(person);
            }
            else if (person.VenueId != command.Venue)
            {
                return Result<SavedStaff>.Failure(OtherVenue);
            }

            person.Rename(command.Name ?? person.Name);

            // Com a senha nova, as sessões abertas com a anterior deixam de valer.
            var password = StaffPassword.Generate();
            person.SetPassword(ids.NewId(), hasher.HashPassword(person, StaffPassword.Normalize(password)));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return Result<SavedStaff>.Success(new SavedStaff(outcome, new StaffLine(person.UserName, person.Name), password));
        }
    }
}
