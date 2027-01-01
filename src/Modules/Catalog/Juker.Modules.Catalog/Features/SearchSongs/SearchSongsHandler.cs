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

internal sealed class SearchSongsHandler(
    CatalogDbContext db, IVenuesModule venues, TimeProvider time, ILogger<SearchSongsHandler> logger)
    : IQueryHandler<SearchSongsQuery, IReadOnlyList<MediaItem>>
{
    // O texto por último: nada do que a pessoa digitou se confunde com os outros campos.
    private static readonly Action<ILogger, Guid, bool, string, Exception?> LogNothingFound =
        LoggerMessage.Define<Guid, bool, string>(
            LogLevel.Information,
            new EventId(1, nameof(LogNothingFound)),
            "Busca sem resultado no bar {VenueId}, só karaokê {KaraokeOnly}: {Text}");

    private static readonly Action<ILogger, Guid, Exception?> LogNotCounted = LoggerMessage.Define<Guid>(
        LogLevel.Error, new EventId(2, nameof(LogNotCounted)), "A busca sem resultado no bar {VenueId} não entrou na conta");

    public async Task<Result<IReadOnlyList<MediaItem>>> Handle(SearchSongsQuery query, CancellationToken ct)
    {
        if (!SongSearch.HasWords(query.Text))
        {
            return Result<IReadOnlyList<MediaItem>>.Success([]);
        }

        var rules = await venues.GetRulesAsync(query.Venue, ct).ConfigureAwait(false);
        var playable = db.CatalogSongs
            .OfGenres(rules.Genres)
            .Where(song => song.Item.Playable && song.Item.Duration <= rules.MaxVideoDuration);
        if (query.KaraokeOnly)
        {
            playable = playable.Where(song => song.Item.Kind == MediaKind.Karaoke);
        }

        var songs = await playable.ToListAsync(ct).ConfigureAwait(false);
        var allowed = songs.Where(song => RequestRule.Allows(song, rules)).Select(song => song.Item);
        var found = SongSearch.Find(query.Text, query.KaraokeOnly, [.. allowed]);
        if (found.Count == 0 && query.CountMiss)
        {
            LogNothingFound(logger, query.Venue.Value, query.KaraokeOnly, OnOneLine(SongSearch.Trim(query.Text)), null);
            await CountMissAsync(query, rules.NightOf(time.GetUtcNow())).ConfigureAwait(false);
        }

        return Result<IReadOnlyList<MediaItem>>.Success([.. found.Select(song => song.WithThumbnail())]);
    }

    // Sem o token da requisição: quem fecha a página no meio também procurou.
    private async Task CountMissAsync(SearchSongsQuery query, DateOnly night)
    {
        var text = MissedSearch.TextOf(query.Text, query.KaraokeOnly);
        if (text.Length == 0)
        {
            return;
        }

        try
        {
            await db.CountMissAsync(query.Venue, night, text, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // A conta é para o dono do bar: a falha dela não pode tirar a resposta de quem procurou.
            LogNotCounted(logger, query.Venue.Value, exception);
        }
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
