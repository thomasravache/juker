#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0011): lança NotImplementedException até a implementação
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Cli;

/// <summary>O texto que <c>venue</c> e <c>staff</c> mostram quando dão certo (SPEC-0011, seção 6), sem quebra de linha no fim.</summary>
public static class CommandOutput
{
    /// <param name="staff">A equipe, já em ordem de usuário.</param>
    /// <param name="publicUrl">O endereço do site, ou nulo: aí sai só o caminho.</param>
    public static string Venue(VenueOutcome outcome, VenueInfo venue, VenueRules rules, IReadOnlyList<StaffLine> staff, string? publicUrl) =>
        throw new NotImplementedException();

    /// <param name="password">A senha gerada, com os hifens.</param>
    /// <param name="publicUrl">O endereço do site, ou nulo: aí sai só o caminho.</param>
    public static string Staff(StaffOutcome outcome, VenueInfo venue, StaffLine person, string password, string? publicUrl) =>
        throw new NotImplementedException();
}
