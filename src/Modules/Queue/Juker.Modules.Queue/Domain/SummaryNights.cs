using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Queue.Domain;

/// <summary>As noites que o resumo mostra (SPEC-0039, seção 6).</summary>
public static class SummaryNights
{
    // A atual e as 29 anteriores: mais que isso a limpeza diária já apagou.
    private const int Nights = 30;

    private static readonly TimeOnly Noon = new(12, 0);

    /// <summary>A noite em que o resumo abre.</summary>
    public static DateOnly OpeningNight(VenueRules rules, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(rules);

        // De manhã, o dono quer a noite que acabou, e não a que ainda nem começou.
        var local = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, rules.TimeZoneId).DateTime);
        var night = rules.NightOf(now);
        return local >= rules.NightCutoff && local < Noon ? night.AddDays(-1) : night;
    }

    /// <summary>A noite mais antiga que dá para ver.</summary>
    public static DateOnly FirstNight(VenueRules rules, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(rules);

        return rules.NightOf(now).AddDays(1 - Nights);
    }
}
