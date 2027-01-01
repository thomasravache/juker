using System.Collections.Concurrent;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

/// <summary>Bares e regras em memória. O bar nasce com os termos de uso aceitos.</summary>
public sealed class FakeVenues(TimeProvider time) : IVenuesModule
{
    private static readonly VenueTerms NotAccepted = new(VenueTerms.CurrentVersion, AcceptedBy: null, AcceptedAt: null);

    private readonly ConcurrentDictionary<VenueId, (VenueInfo Venue, VenueRules Rules)> _venues = new();
    private readonly ConcurrentDictionary<VenueId, VenueTerms> _terms = new();

    /// <summary>Acrescenta um bar com as regras dele. Repetir o bar troca os dados e as regras, e o aceite fica como está.</summary>
    public void Add(VenueInfo venue, VenueRules rules)
    {
        ArgumentNullException.ThrowIfNull(venue);
        ArgumentNullException.ThrowIfNull(rules);
        _venues[venue.Id] = (venue, rules);
        _terms.TryAdd(venue.Id, new VenueTerms(VenueTerms.CurrentVersion, "Equipe de Teste", time.GetUtcNow()));
    }

    /// <summary>Tira o aceite deste bar, como o de quem nunca abriu o painel.</summary>
    public void ForgetTerms(VenueId venue) => _terms[venue] = NotAccepted;

    public Task<VenueInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken) =>
        Task.FromResult(_venues.Values
            .Select(entry => entry.Venue)
            .FirstOrDefault(venue => string.Equals(venue.Slug, slug, StringComparison.OrdinalIgnoreCase)));

    public Task<VenueInfo?> FindAsync(VenueId venue, CancellationToken cancellationToken) =>
        Task.FromResult(_venues.TryGetValue(venue, out var entry) ? entry.Venue : null);

    public Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken) =>
        _venues.TryGetValue(venue, out var entry)
            ? Task.FromResult(entry.Rules)
            : throw new InvalidOperationException($"O bar {venue.Value} não existe. Prepare-o com FakeVenues.Add.");

    public async Task<Result> UpdateAsync(StaffIdentity staff, VenueSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(settings);
        var rules = await GetRulesAsync(staff.Venue, cancellationToken);
        var errors = settings.FindErrors();
        if (errors.Count > 0)
        {
            return Result.Failure(new Error("SETTINGS_INVALID", "Confira os campos marcados.", ErrorType.Validation) { Details = errors });
        }

        var venue = _venues[staff.Venue].Venue with { Name = settings.Name.Trim() };
        _venues[staff.Venue] = (venue, rules with
        {
            ComandaMin = settings.ComandaMin,
            ComandaMax = settings.ComandaMax,
            MaxPendingPerComanda = settings.MaxPendingPerComanda,
            MaxVideoDuration = TimeSpan.FromMinutes(settings.MaxVideoMinutes),
            RepeatWindow = TimeSpan.FromMinutes(settings.RepeatMinutes),
            VotesToRemove = settings.VotesToRemove,
            ExternalSearchesPerComanda = settings.ExternalSearchesPerComanda,
            Karaoke = settings.Karaoke,
            Genres = settings.Genres,
            ExternalSongsOfAnyGenre = settings.ExternalSongsOfAnyGenre,
        });
        return Result.Success();
    }

    public Task<VenueTerms> GetTermsAsync(VenueId venue, CancellationToken cancellationToken) =>
        _terms.TryGetValue(venue, out var terms)
            ? Task.FromResult(terms)
            : throw new InvalidOperationException($"O bar {venue.Value} não existe. Prepare-o com FakeVenues.Add.");

    public Task<Result> AcceptTermsAsync(StaffIdentity staff, int version, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(staff);
        if (version != VenueTerms.CurrentVersion)
        {
            return Task.FromResult(Result.Failure(
                new Error("TERMS_OUTDATED", "O texto mudou. Leia de novo antes de aceitar.", ErrorType.Conflict)));
        }

        var accepted = new VenueTerms(version, staff.Name, time.GetUtcNow());
        _terms.AddOrUpdate(staff.Venue, accepted, (_, current) => current.Accepted ? current : accepted);
        return Task.FromResult(Result.Success());
    }
}
