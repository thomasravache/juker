using Juker.Modules.Venues.Contracts;

namespace Juker.Web.Admin;

/// <summary>
/// Os campos de "Ajustes" como texto, para a página devolver o que a pessoa digitou (SPEC-0040). Cada um tem o nome da
/// propriedade de <see cref="VenueSettings"/> que ele muda; o que faltou no formulário é nulo.
/// </summary>
public sealed record SettingsForm(
    string? Name,
    string? ComandaMin,
    string? ComandaMax,
    string? MaxPendingPerComanda,
    string? MaxVideoMinutes,
    string? RepeatMinutes,
    string? VotesToRemove,
    string? ExternalSearchesPerComanda);
