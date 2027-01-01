using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>Catálogo e playlist da casa em memória. A busca acha o texto dentro do título ou do artista.</summary>
/// <param name="scopes">De onde vêm as regras do bar. Nulo, todo bar tem as regras de um bar novo.</param>
public sealed class FakeCatalog(IServiceScopeFactory? scopes = null) : ICatalogModule
{
    private const int MinSearchLength = 2;
    private const int MaxResults = 20;

    private static readonly VenueRules NewVenue = new() { ComandaMin = 1, ComandaMax = 300 };

    private readonly Lock _lock = new();
    private readonly List<MediaItem> _media = [];
    private readonly Dictionary<Guid, Genres> _genres = [];
    private readonly Dictionary<VenueId, string[]> _housePlaylists = [];
    private readonly HashSet<(VenueId Venue, Guid MediaId)> _banned = [];
    private readonly Dictionary<(VenueId Venue, DateOnly Night), SearchMiss[]> _searchMisses = [];
    private DateTimeOffset? _oldestCheck;

    /// <summary>Acrescenta uma música, que vale para todos os bares. Repetir o <c>MediaId</c> troca os dados dela.</summary>
    public void Add(MediaItem media) => Add(media, Genres.None);

    /// <summary>Acrescenta uma música importada com estes gêneros. A de <see cref="Add(MediaItem)"/> é importada e está sem gênero.</summary>
    public void Add(MediaItem media, Genres genres)
    {
        ArgumentNullException.ThrowIfNull(media);
        lock (_lock)
        {
            Put(media);
            _genres[media.MediaId] = genres;
        }
    }

    /// <summary>Acrescenta uma música que veio de fora do catálogo: não tem gênero e não entra na contagem.</summary>
    public void AddExternal(MediaItem media)
    {
        ArgumentNullException.ThrowIfNull(media);
        lock (_lock)
        {
            Put(media);
            _genres.Remove(media.MediaId);
        }
    }

    /// <summary>Define a playlist da casa do bar, pelos códigos dos vídeos no fornecedor e nesta ordem.</summary>
    public void SetHousePlaylist(VenueId venue, params string[] videoIds)
    {
        lock (_lock)
        {
            _housePlaylists[venue] = [.. videoIds];
        }
    }

    /// <summary>Define a conferência mais antiga do catálogo, que nasce nula.</summary>
    public void SetOldestCheck(DateTimeOffset? oldestCheck)
    {
        lock (_lock)
        {
            _oldestCheck = oldestCheck;
        }
    }

    /// <summary>Define o que o bar procurou e não achou nesta noite, na ordem em que a lista vem. A busca do dublê não conta nada.</summary>
    public void SetSearchMisses(VenueId venue, DateOnly night, params SearchMiss[] misses)
    {
        lock (_lock)
        {
            _searchMisses[(venue, night)] = [.. misses];
        }
    }

    public async Task<IReadOnlyList<MediaItem>> SearchAsync(
        VenueId venue, string text, bool karaokeOnly, bool countMiss, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        var wanted = text.Trim();
        if (wanted.Length < MinSearchLength)
        {
            return [];
        }

        var rules = await GetRulesAsync(venue, cancellationToken);
        lock (_lock)
        {
            return
            [
                .. Imported()
                    .Select(media => InVenue(venue, media))
                    .Where(media => media.Playable && Allows(media, GenresOf(media.MediaId), rules))
                    .Where(media => !karaokeOnly || media.Kind == MediaKind.Karaoke)
                    .Where(media => media.Title.Contains(wanted, StringComparison.OrdinalIgnoreCase)
                        || media.Artist.Contains(wanted, StringComparison.OrdinalIgnoreCase))
                    .Take(MaxResults),
            ];
        }
    }

    public async Task<IReadOnlyList<MediaItem>> SuggestAsync(VenueId venue, bool karaokeOnly, CancellationToken cancellationToken)
    {
        var rules = await GetRulesAsync(venue, cancellationToken);
        var house = await GetHousePlaylistAsync(venue, cancellationToken);
        return
        [
            .. house
                .Where(media => media.Duration <= rules.MaxVideoDuration && Allows(media, GenresOf(media.MediaId), rules))
                .Where(media => !karaokeOnly || media.Kind == MediaKind.Karaoke)
                .Take(MaxResults),
        ];
    }

    public async Task<MediaItem?> FindAsync(VenueId venue, Guid mediaId, CancellationToken cancellationToken)
    {
        var rules = await GetRulesAsync(venue, cancellationToken);
        lock (_lock)
        {
            return _media.Find(media => media.MediaId == mediaId) is { } media
                ? InVenue(venue, Allows(media, GenresOf(mediaId), rules) ? media : media with { Playable = false })
                : null;
        }
    }

    public Task<IReadOnlyList<MediaItem>> GetHousePlaylistAsync(VenueId venue, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<MediaItem>>(
            [
                .. _housePlaylists.GetValueOrDefault(venue, [])
                    .Select(videoId => _media.Find(media => string.Equals(media.ExternalId, videoId, StringComparison.Ordinal)))
                    .OfType<MediaItem>()
                    .Select(media => InVenue(venue, media))
                    .Where(media => media.Playable),
            ]);
        }
    }

    public Task MarkUnplayableAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var index = _media.FindIndex(media => media.MediaId == mediaId);
            if (index >= 0)
            {
                _media[index] = _media[index] with { Playable = false };
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>O que o cliente do bar pode pedir, pela mesma regra do módulo: o dublê só enxerga os contratos, e ela não está neles.</summary>
    /// <param name="genres">Os gêneros da importada, ou nulo para a que veio de fora.</param>
    internal static bool Allows(MediaItem media, Genres? genres, VenueRules rules) =>
        (rules.Karaoke || media.Kind != MediaKind.Karaoke)
        && (rules.Genres == Genres.None
            || (genres is { } known ? (known & rules.Genres) != Genres.None : rules.ExternalSongsOfAnyGenre));

    /// <summary>Os gêneros desta música, ou nulo se ninguém a importou.</summary>
    internal Genres? GenresOf(Guid mediaId)
    {
        lock (_lock)
        {
            return _genres.TryGetValue(mediaId, out var genres) ? genres : null;
        }
    }

    /// <summary>A música de fora passa a ser karaokê. Quem decide é o <see cref="FakeExternalCatalog"/>.</summary>
    internal void MarkKaraoke(Guid mediaId)
    {
        lock (_lock)
        {
            var index = _media.FindIndex(media => media.MediaId == mediaId);
            if (index >= 0)
            {
                _media[index] = _media[index] with { Kind = MediaKind.Karaoke };
            }
        }
    }

    public Task SetBannedAsync(VenueId venue, Guid mediaId, bool banned, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (banned)
            {
                _banned.Add((venue, mediaId));
            }
            else
            {
                _banned.Remove((venue, mediaId));
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MediaItem>> ListBannedAsync(VenueId venue, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<MediaItem>>(
            [
                .. _media
                    .Where(media => _banned.Contains((venue, media.MediaId)))
                    .Select(media => InVenue(venue, media))
                    .OrderBy(media => media.Title, StringComparer.OrdinalIgnoreCase),
            ]);
        }
    }

    public Task<CatalogHealth> GetHealthAsync(VenueId venue, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var unplayable = Imported().Count(media => !InVenue(venue, media).Playable);
            return Task.FromResult(new CatalogHealth(Imported().Count(), unplayable, _oldestCheck));
        }
    }

    public Task<GenreCounts> CountByGenreAsync(VenueId venue, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var songs = Imported().Where(media => InVenue(venue, media).Playable).Select(media => _genres[media.MediaId]).ToList();
            return Task.FromResult(new GenreCounts(
                GenreList.All.ToDictionary(genre => genre.Genre, genre => songs.Count(genres => genres.HasFlag(genre.Genre))),
                songs.Count(genres => genres == Genres.None)));
        }
    }

    public Task<IReadOnlyList<SearchMiss>> ListSearchMissesAsync(
        VenueId venue, DateOnly night, int limit, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<SearchMiss>>([.. _searchMisses.GetValueOrDefault((venue, night), []).Take(limit)]);
        }
    }

    private void Put(MediaItem media)
    {
        var index = _media.FindIndex(existing => existing.MediaId == media.MediaId);
        if (index < 0)
        {
            _media.Add(media);
        }
        else
        {
            _media[index] = media;
        }
    }

    // Só a importada tem os gêneros guardados, mesmo que seja nenhum.
    private IEnumerable<MediaItem> Imported() => _media.Where(media => _genres.ContainsKey(media.MediaId));

    private Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken) =>
        scopes is null ? Task.FromResult(NewVenue) : scopes.GetRulesAsync(venue, cancellationToken);

    // A música como este bar a vê: a vetada não toca.
    private MediaItem InVenue(VenueId venue, MediaItem media) =>
        _banned.Contains((venue, media.MediaId)) ? media with { Playable = false } : media;
}
