using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.FindSong;

internal sealed class FindSongHandler(CatalogDbContext db, ExternalSwitch externals) : IQueryHandler<FindSongQuery, MediaItem?>
{
    public async Task<Result<MediaItem?>> Handle(FindSongQuery query, CancellationToken ct)
    {
        var found = await db.Items
            .Where(item => item.MediaId == query.MediaId)
            .Join(db.Media, item => item.MediaId, media => media.Id, (item, media) => new { Item = item, media.IsExternal })
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false);
        if (found is null)
        {
            return Result<MediaItem?>.Success(null);
        }

        // Com o bar desligado, a música de fora que ainda não foi pedida não pode mais ser.
        var isOff = found.IsExternal && !await externals.IsEnabledAsync(query.Venue, ct).ConfigureAwait(false);
        return Result<MediaItem?>.Success((isOff ? found.Item with { Playable = false } : found.Item).WithThumbnail());
    }
}
