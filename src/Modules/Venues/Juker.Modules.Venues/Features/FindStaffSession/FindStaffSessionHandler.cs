using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.FindStaffSession;

internal sealed class FindStaffSessionHandler(VenuesDbContext db, TimeProvider time) : IQueryHandler<FindStaffSessionQuery, StaffIdentity?>
{
    public async Task<Result<StaffIdentity?>> Handle(FindStaffSessionQuery query, CancellationToken ct)
    {
        var tokenHash = SessionToken.Hash(query.Token);
        var now = time.GetUtcNow();

        // A senha entra na junção: a sessão aberta com uma senha que já foi trocada não acha ninguém.
        var sessions =
            from session in db.SessionsOfAllVenues
            where session.TokenHash == tokenHash && session.ExpiresAt > now
            join person in db.StaffOfAllVenues
                on new { Id = session.StaffId, session.PasswordId } equals new { person.Id, person.PasswordId }
            select new StaffIdentity(person.Id, person.VenueId, person.Name);
        return Result<StaffIdentity?>.Success(await sessions.SingleOrDefaultAsync(ct).ConfigureAwait(false));
    }
}
