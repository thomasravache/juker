using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Sessions.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Sessions.Features.FindGuestSession;

internal sealed class FindGuestSessionHandler(SessionsDbContext db, IVenuesModule venues, TimeProvider time)
    : IQueryHandler<FindGuestSessionQuery, GuestIdentity?>
{
    public async Task<Result<GuestIdentity?>> Handle(FindGuestSessionQuery query, CancellationToken ct)
    {
        var tokenHash = SessionToken.Hash(query.Token);
        var guest = await db.EntriesOfAllVenues
            .Where(entry => entry.TokenHash == tokenHash)
            .Select(entry => new GuestIdentity(entry.VenueId, entry.Night, entry.Comanda, entry.DeviceId))
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false);
        if (guest is null)
        {
            return Result<GuestIdentity?>.Success(null);
        }

        // Pelas regras de agora, e não pelas de quando a pessoa entrou: a hora da virada pode ter mudado.
        var rules = await venues.GetRulesAsync(guest.Venue, ct).ConfigureAwait(false);
        return Result<GuestIdentity?>.Success(rules.NightOf(time.GetUtcNow()) == guest.Night ? guest : null);
    }
}
