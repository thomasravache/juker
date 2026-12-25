using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Bares e regras em memória.</summary>
public sealed class FakeVenues : IVenuesModule
{
    /// <summary>Acrescenta um bar com as regras dele.</summary>
    public void Add(VenueInfo venue, VenueRules rules) => throw new NotImplementedException();

    public Task<VenueInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<VenueInfo?> FindAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();
}
