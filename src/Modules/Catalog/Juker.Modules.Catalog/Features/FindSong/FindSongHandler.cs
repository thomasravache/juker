using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.FindSong;

internal sealed class FindSongHandler(CatalogDbContext db) : IQueryHandler<FindSongQuery, MediaItem?>
{
    public async Task<Result<MediaItem?>> Handle(FindSongQuery query, CancellationToken ct)
    {
        var item = await db.Items.SingleOrDefaultAsync(item => item.MediaId == query.MediaId, ct).ConfigureAwait(false);
        return Result<MediaItem?>.Success(item?.WithThumbnail());
    }
}
