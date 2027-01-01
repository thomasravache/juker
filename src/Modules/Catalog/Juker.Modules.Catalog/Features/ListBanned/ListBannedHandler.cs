using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.ListBanned;

internal sealed class ListBannedHandler(CatalogDbContext db) : IQueryHandler<ListBannedQuery, IReadOnlyList<MediaItem>>
{
    public async Task<Result<IReadOnlyList<MediaItem>>> Handle(ListBannedQuery query, CancellationToken ct)
    {
        var banned = await db.MediaBans
            .Join(db.Songs, ban => ban.MediaId, song => song.Item.MediaId, (_, song) => song.Item)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        // Aqui, e não no banco, onde o lugar do acento e da maiúscula depende do idioma da instalação.
        return Result<IReadOnlyList<MediaItem>>.Success(
        [
            .. banned
                .OrderBy(item => PlainText.Of(item.Title), StringComparer.Ordinal)
                .ThenBy(item => PlainText.Of(item.Artist), StringComparer.Ordinal)
                .ThenBy(item => item.ExternalId, StringComparer.Ordinal)
                .Select(item => item.WithThumbnail()),
        ]);
    }
}
