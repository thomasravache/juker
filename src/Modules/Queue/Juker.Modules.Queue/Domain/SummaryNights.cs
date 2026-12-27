using Juker.Modules.Venues.Contracts;

#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0039): lança NotImplementedException até a implementação

namespace Juker.Modules.Queue.Domain;

/// <summary>As noites que o resumo mostra (SPEC-0039, seção 6).</summary>
public static class SummaryNights
{
    /// <summary>A noite em que o resumo abre.</summary>
    public static DateOnly OpeningNight(VenueRules rules, DateTimeOffset now) => throw new NotImplementedException();

    /// <summary>A noite mais antiga que dá para ver.</summary>
    public static DateOnly FirstNight(VenueRules rules, DateTimeOffset now) => throw new NotImplementedException();
}
