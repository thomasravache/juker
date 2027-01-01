using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.SuggestSongs;

internal sealed class SuggestSongsHandler(CatalogDbContext db, IVenuesModule venues) : IQueryHandler<SuggestSongsQuery, IReadOnlyList<MediaItem>>
{
    private const int MaxSongs = 20;

    public async Task<Result<IReadOnlyList<MediaItem>>> Handle(SuggestSongsQuery query, CancellationToken ct)
    {
        var rules = await venues.GetRulesAsync(query.Venue, ct).ConfigureAwait(false);
        var house = await db.HouseSongs.OfGenres(rules.Genres).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<MediaItem>>.Success(
        [
            .. house
                .Where(song => RequestRule.Allows(song, rules))
                .Select(song => song.Item)
                .Where(song => song.Duration <= rules.MaxVideoDuration && (!query.KaraokeOnly || song.Kind == MediaKind.Karaoke))
                .Take(MaxSongs)
                .Select(song => song.WithThumbnail()),
        ]);
    }
}
