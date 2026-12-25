using Juker.SharedKernel;

namespace Juker.Modules.Venues.Contracts;

/// <summary>Bares e as regras de cada um.</summary>
public interface IVenuesModule
{
    Task<VenueInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken);

    Task<VenueInfo?> FindAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>As regras em vigor. Bar que não existe é erro de programação (exceção).</summary>
    Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken);
}
