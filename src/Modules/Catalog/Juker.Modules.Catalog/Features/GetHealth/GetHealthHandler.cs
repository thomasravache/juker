using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.GetHealth;

internal sealed class GetHealthHandler(CatalogDbContext db) : IQueryHandler<GetHealthQuery, CatalogHealth>
{
    public async Task<Result<CatalogHealth>> Handle(GetHealthQuery query, CancellationToken ct)
    {
        var health = await db.Media
            .Where(media => !media.IsExternal)
            .Select(media => new { media.CheckedAt, Playable = media.Available && !db.MediaBans.Any(ban => ban.MediaId == media.Id) })
            .GroupBy(_ => 1)
            .Select(songs => new CatalogHealth(
                songs.Count(), songs.Count(song => !song.Playable), songs.Min(song => (DateTimeOffset?)song.CheckedAt)))
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false);
        return Result<CatalogHealth>.Success(health ?? new CatalogHealth(Songs: 0, Unplayable: 0, OldestCheck: null));
    }
}
