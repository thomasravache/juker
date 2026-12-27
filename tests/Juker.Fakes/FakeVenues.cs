#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0047): os termos ganham o comportamento junto com os testes
using System.Collections.Concurrent;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

/// <summary>Bares e regras em memória.</summary>
public sealed class FakeVenues : IVenuesModule
{
    private readonly ConcurrentDictionary<VenueId, (VenueInfo Venue, VenueRules Rules)> _venues = new();

    /// <summary>Acrescenta um bar com as regras dele. Repetir o bar troca os dados e as regras.</summary>
    public void Add(VenueInfo venue, VenueRules rules)
    {
        ArgumentNullException.ThrowIfNull(venue);
        ArgumentNullException.ThrowIfNull(rules);
        _venues[venue.Id] = (venue, rules);
    }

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
        });
        return Result.Success();
    }

    public Task<VenueTerms> GetTermsAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<Result> AcceptTermsAsync(StaffIdentity staff, int version, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
