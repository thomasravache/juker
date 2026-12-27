using System.Globalization;
using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Catalog.Features.SearchSongs;

internal sealed class SearchSongsHandler(CatalogDbContext db, IVenuesModule venues, ILogger<SearchSongsHandler> logger)
    : IQueryHandler<SearchSongsQuery, IReadOnlyList<MediaItem>>
{
    // O texto por último: nada do que a pessoa digitou se confunde com os outros campos.
    private static readonly Action<ILogger, Guid, bool, string, Exception?> LogNothingFound =
        LoggerMessage.Define<Guid, bool, string>(
            LogLevel.Information,
            new EventId(1, nameof(LogNothingFound)),
            "Busca sem resultado no bar {VenueId}, só karaokê {KaraokeOnly}: {Text}");

    public async Task<Result<IReadOnlyList<MediaItem>>> Handle(SearchSongsQuery query, CancellationToken ct)
    {
        if (!SongSearch.HasWords(query.Text))
        {
            return Result<IReadOnlyList<MediaItem>>.Success([]);
        }

        var rules = await venues.GetRulesAsync(query.Venue, ct).ConfigureAwait(false);
        var playable = db.CatalogItems.Where(item => item.Playable && item.Duration <= rules.MaxVideoDuration);
        if (query.KaraokeOnly)
        {
            playable = playable.Where(item => item.Kind == MediaKind.Karaoke);
        }

        var songs = await playable.ToListAsync(ct).ConfigureAwait(false);
        var found = SongSearch.Find(query.Text, query.KaraokeOnly, songs);
        if (found.Count == 0)
        {
            LogNothingFound(logger, query.Venue.Value, query.KaraokeOnly, OnOneLine(SongSearch.Trim(query.Text)), null);
        }

        return Result<IReadOnlyList<MediaItem>>.Success([.. found.Select(song => song.WithThumbnail())]);
    }

    // Quebra de linha no texto forjaria outra linha no log.
    private static string OnOneLine(string text) => string.Create(text.Length, text, (line, source) =>
    {
        for (var i = 0; i < line.Length; i++)
        {
            var breaksLine = char.GetUnicodeCategory(source[i])
                is UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
            line[i] = breaksLine ? ' ' : source[i];
        }
    });
}
