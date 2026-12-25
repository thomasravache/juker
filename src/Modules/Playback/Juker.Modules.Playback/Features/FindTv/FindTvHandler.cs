using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Playback.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Playback.Features.FindTv;

internal sealed class FindTvHandler(PlaybackDbContext db, TimeProvider time) : IQueryHandler<FindTvQuery, TvIdentity?>
{
    public async Task<Result<TvIdentity?>> Handle(FindTvQuery query, CancellationToken ct)
    {
        var tokenHash = SessionToken.Hash(query.Token);
        var now = time.GetUtcNow();
        return Result<TvIdentity?>.Success(await db.PlayersOfAllVenues
            .Where(player => player.TokenHash == tokenHash && player.ExpiresAt > now)
            .Select(player => new TvIdentity(player.VenueId))
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false));
    }
}
