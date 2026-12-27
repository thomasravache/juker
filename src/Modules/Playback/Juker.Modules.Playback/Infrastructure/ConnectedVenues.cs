using Juker.Infrastructure.Telemetry;
using Juker.Modules.Playback.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Playback.Infrastructure;

/// <summary>Os bares com TV conectada, para os avisos (SPEC-0008).</summary>
internal sealed class ConnectedVenues(PlaybackDbContext db, TimeProvider time) : IConnectedVenues
{
    public async Task<IReadOnlyList<VenueId>> ListAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return await db.PlayersOfAllVenues
            .Where(player => player.TokenHash != null && player.ExpiresAt > now)
            .Select(player => player.VenueId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
