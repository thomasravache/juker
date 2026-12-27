using Juker.SharedKernel;

namespace Juker.Modules.Venues.Contracts;

/// <summary>Bares e as regras de cada um.</summary>
public interface IVenuesModule
{
    Task<VenueInfo?> FindBySlugAsync(string slug, CancellationToken cancellationToken);

    Task<VenueInfo?> FindAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>As regras em vigor. Bar que não existe é erro de programação (exceção).</summary>
    Task<VenueRules> GetRulesAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>
    /// Troca o nome e as regras do bar desta pessoa. Falha: <c>SETTINGS_INVALID</c>, com os textos por campo em
    /// <see cref="Error.Details"/>. Nada é gravado pela metade.
    /// </summary>
    Task<Result> UpdateAsync(StaffIdentity staff, VenueSettings settings, CancellationToken cancellationToken);

    /// <summary>Os termos em vigor e o aceite deste bar para esta versão, se houver.</summary>
    Task<VenueTerms> GetTermsAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>
    /// Aceita os termos em nome do bar desta pessoa. Falha: <c>TERMS_OUTDATED</c>, se a versão não é a em vigor. Já aceito é
    /// sucesso, e vale o primeiro aceite.
    /// </summary>
    Task<Result> AcceptTermsAsync(StaffIdentity staff, int version, CancellationToken cancellationToken);
}
