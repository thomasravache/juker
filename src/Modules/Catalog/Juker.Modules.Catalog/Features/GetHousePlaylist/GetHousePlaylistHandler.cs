using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.GetHousePlaylist;

internal sealed class GetHousePlaylistHandler(CatalogDbContext db) : IQueryHandler<GetHousePlaylistQuery, IReadOnlyList<MediaItem>>
{
    public async Task<Result<IReadOnlyList<MediaItem>>> Handle(GetHousePlaylistQuery query, CancellationToken ct)
    {
        var playlist = await db.HousePlaylist
            .Join(db.Items, entry => entry.MediaId, item => item.MediaId, (entry, item) => new { entry.Position, Item = item })
            .Where(entry => entry.Item.Playable)
            .OrderBy(entry => entry.Position)
            .Select(entry => entry.Item)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return Result<IReadOnlyList<MediaItem>>.Success([.. playlist.Select(item => item.WithThumbnail())]);
    }
}
