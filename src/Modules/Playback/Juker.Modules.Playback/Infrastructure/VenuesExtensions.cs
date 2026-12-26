using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Infrastructure;

internal static class VenuesExtensions
{
    /// <summary>O bar de uma TV conectada, que sempre existe.</summary>
    public static async Task<VenueInfo> GetAsync(this IVenuesModule venues, VenueId venue, CancellationToken ct) =>
        await venues.FindAsync(venue, ct).ConfigureAwait(false)
        ?? throw new InvalidOperationException($"O bar {venue.Value} não existe.");
}
