#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0040): o membro novo do dublê chega com os testes dele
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

    public Task<Result> UpdateAsync(StaffIdentity staff, VenueSettings settings, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
