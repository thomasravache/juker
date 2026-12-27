#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0046): AddByLinkAsync ganha o comportamento junto com os testes
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>
/// Busca fora do catálogo em memória: acha o que o teste preparou, igual nos dois modos. O limite é o do bar; texto repetido no
/// mesmo modo não gasta e não vence, e não há cota do servidor. Para pedir uma música achada, ela também precisa estar no
/// catálogo registrado.
/// </summary>
public sealed class FakeExternalCatalog(TimeProvider time, IServiceScopeFactory scopes) : IExternalCatalog
{
    private const int MinSearchLength = 2;
    private const int MaxSearchLength = 80;

    private readonly Lock _lock = new();
    private readonly HashSet<VenueId> _off = [];
    private readonly Dictionary<string, MediaItem[]> _results = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _saved = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Search> _searches = [];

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

    public async Task<bool> IsEnabledAsync(VenueId venue, CancellationToken cancellationToken) =>
        IsOn(venue, (await scopes.GetRulesAsync(venue, cancellationToken)).ExternalSearchesPerComanda);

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
        var limit = (await scopes.GetRulesAsync(guest.Venue, cancellationToken)).ExternalSearchesPerComanda;
        if (!IsOn(guest.Venue, limit))
        {
            return Refuse("EXTERNAL_OFF", "O bar não está aceitando músicas do YouTube.", ErrorType.Forbidden);
        }

        if (await IsBlockedAsync(guest, cancellationToken))
        {
            return Refuse(
                "COMANDA_BLOCKED",
                "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
                ErrorType.Forbidden);
        }

        var wanted = Trim(text);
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
                return Refuse(
                    "EXTERNAL_LIMIT_REACHED", $"Sua comanda já usou {used} desta noite. Procure no catálogo do bar.", ErrorType.TooManyRequests);
            }

            if (!isSaved && !IsAvailable)
            {
                return Refuse(
                    "EXTERNAL_UNAVAILABLE",
                    "A busca no YouTube está indisponível agora. Procure no catálogo do bar.",
                    ErrorType.Unavailable);
            }

            _saved.Add(SavedKey(wanted, karaoke));
            var search = _searches.Find(made =>
                IsOf(made, guest) && made.Karaoke == karaoke && string.Equals(made.Text, wanted, StringComparison.OrdinalIgnoreCase));
            if (search is null)
            {
                search = new Search(Guid.NewGuid(), guest.Venue, guest.Night, guest.Comanda, wanted, karaoke, Spent: !isSaved);
                _searches.Add(search);
            }

            return Result<ExternalResults>.Success(Read(search, guest, limit));
        }
    }

    public async Task<ExternalResults?> FindSearchAsync(GuestIdentity guest, Guid searchId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        var rules = await scopes.GetRulesAsync(guest.Venue, cancellationToken);
        var isTonight = rules.NightOf(time.GetUtcNow()) == guest.Night;
        lock (_lock)
        {
            return isTonight
                && IsOn(guest.Venue, rules.ExternalSearchesPerComanda)
                && _searches.Find(made => made.Id == searchId && IsOf(made, guest)) is { } search
                    ? Read(search, guest, rules.ExternalSearchesPerComanda)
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

        await using var scope = scopes.CreateAsyncScope();
        (scope.ServiceProvider.GetRequiredService<ICatalogModule>() as FakeCatalog)?.MarkKaraoke(mediaId);
    }

    public Task<Result<MediaItem>> AddByLinkAsync(GuestIdentity guest, string link, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    private static string Trim(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= MaxSearchLength ? trimmed : trimmed[..MaxSearchLength];
    }

    // O texto guardado é de um modo só: a barra separa os dois.
    private static string SavedKey(string text, bool karaoke) => $"{(karaoke ? "karaoke" : "")}/{text}";

    private static Result<ExternalResults> Refuse(string code, string message, ErrorType type) =>
        Result<ExternalResults>.Failure(new Error(code, message, type));

    private static bool IsOf(Search search, GuestIdentity guest) =>
        search.Venue == guest.Venue && search.Night == guest.Night && search.Comanda == guest.Comanda;

    private bool IsOn(VenueId venue, int limit)
    {
        lock (_lock)
        {
            return IsConfigured && limit > 0 && !_off.Contains(venue);
        }
    }

    private int Left(GuestIdentity guest, int limit) => Math.Max(0, limit - _searches.Count(search => search.Spent && IsOf(search, guest)));

    private ExternalResults Read(Search search, GuestIdentity guest, int limit) =>
        new(search.Id, search.Text, _results.GetValueOrDefault(search.Text, []), Left(guest, limit), search.Karaoke);

    private async Task<bool> IsBlockedAsync(GuestIdentity guest, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IComandaBlocks>().IsBlockedAsync(guest.Venue, guest.Comanda, cancellationToken);
    }

    /// <param name="Spent">Se gastou da comanda: falso quando o texto já estava guardado.</param>
    private sealed record Search(Guid Id, VenueId Venue, DateOnly Night, int Comanda, string Text, bool Karaoke, bool Spent);
}
