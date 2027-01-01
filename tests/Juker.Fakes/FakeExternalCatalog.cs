using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>
/// Busca fora do catálogo em memória: acha o que o teste preparou, igual nos dois modos. O limite é o do bar; texto repetido no
/// mesmo modo não gasta e não vence, e não há cota do servidor. Só vale o link que o teste preparou, e cada comanda tem 10 por
/// noite. Para pedir uma música achada, ela também precisa estar no catálogo registrado.
/// </summary>
public sealed class FakeExternalCatalog(TimeProvider time, IServiceScopeFactory scopes) : IExternalCatalog
{
    private const int MinSearchLength = 2;
    private const int MaxSearchLength = 80;
    private const int MaxLinks = 10;

    private static readonly Error Off = new("EXTERNAL_OFF", "O bar não está aceitando músicas do YouTube.", ErrorType.Forbidden);

    private static readonly Error ComandaBlocked = new(
        "COMANDA_BLOCKED",
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
        ErrorType.Forbidden);

    private readonly Lock _lock = new();
    private readonly HashSet<VenueId> _off = [];
    private readonly Dictionary<string, MediaItem[]> _results = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _saved = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Search> _searches = [];
    private readonly Dictionary<string, MediaItem?> _links = new(StringComparer.Ordinal);
    private readonly HashSet<Guid> _knownMedia = [];
    private readonly List<GuestIdentity> _spentLinks = [];

    /// <summary>Se há chave da API.</summary>
    public bool IsConfigured { get; set; } = true;

    /// <summary>Se o fornecedor responde. Falso recusa toda busca que não esteja guardada.</summary>
    public bool IsAvailable { get; set; } = true;

    /// <summary>Define o que este texto acha, nesta ordem. Texto não preparado não acha nada.</summary>
    public void SetResults(string text, params MediaItem[] items)
    {
        lock (_lock)
        {
            _results[Trim(text)] = [.. items];
        }
    }

    /// <summary>Define o vídeo deste link, ou nulo para um vídeo que não serve. Link não preparado não é de um vídeo do YouTube.</summary>
    public void SetLink(string link, MediaItem? item)
    {
        lock (_lock)
        {
            _links[link.Trim()] = item;
        }
    }

    public async Task<bool> IsEnabledAsync(VenueId venue, CancellationToken cancellationToken) =>
        IsOn(venue, await scopes.GetRulesAsync(venue, cancellationToken));

    public Task SetEnabledAsync(VenueId venue, bool enabled, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (enabled)
            {
                _off.Remove(venue);
            }
            else
            {
                _off.Add(venue);
            }
        }

        return Task.CompletedTask;
    }

    public async Task<int> CountSearchesLeftAsync(GuestIdentity guest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        var rules = await scopes.GetRulesAsync(guest.Venue, cancellationToken);
        lock (_lock)
        {
            return Left(guest, rules.ExternalSearchesPerComanda);
        }
    }

    public async Task<Result<ExternalResults>> SearchAsync(GuestIdentity guest, string text, bool karaoke, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        ArgumentNullException.ThrowIfNull(text);
        var rules = await scopes.GetRulesAsync(guest.Venue, cancellationToken);
        var limit = rules.ExternalSearchesPerComanda;
        if (!IsOn(guest.Venue, rules))
        {
            return Refuse<ExternalResults>(Off);
        }

        if (await IsBlockedAsync(guest, cancellationToken))
        {
            return Refuse<ExternalResults>(ComandaBlocked);
        }

        var wanted = Trim(text);
        var catalog = await GetCatalogAsync();
        lock (_lock)
        {
            if (wanted.Length < MinSearchLength)
            {
                return Result<ExternalResults>.Success(new ExternalResults(Guid.Empty, wanted, [], Left(guest, limit), karaoke));
            }

            var isSaved = _saved.Contains(SavedKey(wanted, karaoke));
            if (!isSaved && Left(guest, limit) == 0)
            {
                var used = limit == 1 ? "a busca" : $"as {limit} buscas";
                return Refuse<ExternalResults>(new Error(
                    "EXTERNAL_LIMIT_REACHED", $"Sua comanda já usou {used} desta noite. Procure no catálogo do bar.", ErrorType.TooManyRequests));
            }

            if (!isSaved && !IsAvailable)
            {
                return Refuse<ExternalResults>(new Error(
                    "EXTERNAL_UNAVAILABLE",
                    "A busca no YouTube está indisponível agora. Procure no catálogo do bar.",
                    ErrorType.Unavailable));
            }

            _saved.Add(SavedKey(wanted, karaoke));
            var search = _searches.Find(made =>
                IsOf(made, guest) && made.Karaoke == karaoke && string.Equals(made.Text, wanted, StringComparison.OrdinalIgnoreCase));
            if (search is null)
            {
                search = new Search(Guid.NewGuid(), guest.Venue, guest.Night, guest.Comanda, wanted, karaoke, Spent: !isSaved);
                _searches.Add(search);
            }

            return Result<ExternalResults>.Success(Read(search, guest, rules, catalog));
        }
    }

    public async Task<ExternalResults?> FindSearchAsync(GuestIdentity guest, Guid searchId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        var rules = await scopes.GetRulesAsync(guest.Venue, cancellationToken);
        var isTonight = rules.NightOf(time.GetUtcNow()) == guest.Night;
        var catalog = await GetCatalogAsync();
        lock (_lock)
        {
            return isTonight
                && IsOn(guest.Venue, rules)
                && _searches.Find(made => made.Id == searchId && IsOf(made, guest)) is { } search
                    ? Read(search, guest, rules, catalog)
                    : null;
        }
    }

    public async Task MarkKaraokeAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        var isTonight = (await scopes.GetRulesAsync(guest.Venue, cancellationToken)).NightOf(time.GetUtcNow()) == guest.Night;
        lock (_lock)
        {
            var isFound = _searches
                .Where(search => search.Karaoke && IsOf(search, guest))
                .SelectMany(search => _results.GetValueOrDefault(search.Text, []))
                .Any(item => item.MediaId == mediaId && item.Kind == MediaKind.Other);
            if (!isTonight || !isFound)
            {
                return;
            }

            // A música é uma só: a marca aparece em toda busca que a traz.
            foreach (var text in _results.Keys.ToList())
            {
                _results[text] = [.. _results[text].Select(item => item.MediaId == mediaId ? item with { Kind = MediaKind.Karaoke } : item)];
            }
        }

        (await GetCatalogAsync())?.MarkKaraoke(mediaId);
    }

    public async Task<Result<MediaItem>> AddByLinkAsync(GuestIdentity guest, string link, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        ArgumentNullException.ThrowIfNull(link);
        var rules = await scopes.GetRulesAsync(guest.Venue, cancellationToken);
        if (!IsOn(guest.Venue, rules))
        {
            return Refuse<MediaItem>(Off);
        }

        if (await IsBlockedAsync(guest, cancellationToken))
        {
            return Refuse<MediaItem>(ComandaBlocked);
        }

        MediaItem? item;
        lock (_lock)
        {
            if (!_links.TryGetValue(link.Trim(), out item))
            {
                return Refuse<MediaItem>(new Error("LINK_INVALID", "Esse link não é de um vídeo do YouTube.", ErrorType.Validation));
            }
        }

        // O catálogo sabe o que ele já tem e o que este bar vetou.
        var saved = item is null ? null : await FindInCatalogAsync(guest.Venue, item.MediaId, cancellationToken);
        lock (_lock)
        {
            var isKnown = saved is not null || (item is not null && _knownMedia.Contains(item.MediaId));
            if (!isKnown)
            {
                if (_spentLinks.Count(spent => IsSameComanda(spent, guest)) >= MaxLinks)
                {
                    return Refuse<MediaItem>(new Error(
                        "LINK_LIMIT_REACHED", $"Sua comanda já usou os {MaxLinks} links desta noite.", ErrorType.TooManyRequests));
                }

                if (!IsAvailable)
                {
                    return Refuse<MediaItem>(new Error(
                        "EXTERNAL_UNAVAILABLE",
                        "Não deu para conferir esse link agora. Procure no catálogo ou tente de novo daqui a pouco.",
                        ErrorType.Unavailable));
                }

                _spentLinks.Add(guest);
                if (item is not null)
                {
                    _knownMedia.Add(item.MediaId);
                }
            }
        }

        return (saved ?? item) switch
        {
            { Playable: true } song when song.Duration <= rules.MaxVideoDuration => Result<MediaItem>.Success(song),
            { Playable: true } => Refuse<MediaItem>(new Error(
                "MEDIA_TOO_LONG", "Essa música passa do limite de duração do bar.", ErrorType.BusinessRule)),
            _ => Refuse<MediaItem>(new Error("MEDIA_UNAVAILABLE", "Essa música não está disponível agora.", ErrorType.BusinessRule)),
        };
    }

    private static string Trim(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= MaxSearchLength ? trimmed : trimmed[..MaxSearchLength];
    }

    // O texto guardado é de um modo só: a barra separa os dois.
    private static string SavedKey(string text, bool karaoke) => $"{(karaoke ? "karaoke" : "")}/{text}";

    private static Result<T> Refuse<T>(Error error) => Result<T>.Failure(error);

    private static bool IsSameComanda(GuestIdentity one, GuestIdentity other) =>
        one.Venue == other.Venue && one.Night == other.Night && one.Comanda == other.Comanda;

    private static bool IsOf(Search search, GuestIdentity guest) =>
        search.Venue == guest.Venue && search.Night == guest.Night && search.Comanda == guest.Comanda;

    private bool IsOn(VenueId venue, VenueRules rules)
    {
        lock (_lock)
        {
            return IsConfigured && rules.HasExternalSongs && !_off.Contains(venue);
        }
    }

    private int Left(GuestIdentity guest, int limit) => Math.Max(0, limit - _searches.Count(search => search.Spent && IsOf(search, guest)));

    private ExternalResults Read(Search search, GuestIdentity guest, VenueRules rules, FakeCatalog? catalog)
    {
        // Como no módulo: o vídeo de uma busca de karaokê é pedido como karaokê, mesmo sem a marca.
        var allowed = _results.GetValueOrDefault(search.Text, [])
            .Where(item => FakeCatalog.Allows(
                search.Karaoke ? item with { Kind = MediaKind.Karaoke } : item, catalog?.GenresOf(item.MediaId), rules));
        return new ExternalResults(
            search.Id, search.Text, [.. allowed], Left(guest, rules.ExternalSearchesPerComanda), search.Karaoke);
    }

    private async Task<bool> IsBlockedAsync(GuestIdentity guest, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IComandaBlocks>().IsBlockedAsync(guest.Venue, guest.Comanda, cancellationToken);
    }

    // O catálogo registrado, se também é um dublê: é ele que sabe os gêneros das músicas que alguém importou.
    private async Task<FakeCatalog?> GetCatalogAsync()
    {
        await using var scope = scopes.CreateAsyncScope();
        return scope.ServiceProvider.GetRequiredService<ICatalogModule>() as FakeCatalog;
    }

    private async Task<MediaItem?> FindInCatalogAsync(VenueId venue, Guid mediaId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICatalogModule>().FindAsync(venue, mediaId, cancellationToken);
    }

    /// <param name="Spent">Se gastou da comanda: falso quando o texto já estava guardado.</param>
    private sealed record Search(Guid Id, VenueId Venue, DateOnly Night, int Comanda, string Text, bool Karaoke, bool Spent);
}
