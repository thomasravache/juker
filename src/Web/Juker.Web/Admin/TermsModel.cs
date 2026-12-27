using Juker.Modules.Venues.Contracts;

namespace Juker.Web.Admin;

/// <summary>Tudo o que a página dos termos mostra (SPEC-0047).</summary>
/// <param name="TimeZoneId">O fuso do bar, para a hora do aceite.</param>
/// <param name="Error">Por que o aceite foi recusado, ou nulo.</param>
public sealed record TermsModel(VenueTerms Terms, string TimeZoneId, string? Error = null);
