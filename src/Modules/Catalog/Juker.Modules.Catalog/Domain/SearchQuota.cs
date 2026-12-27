namespace Juker.Modules.Catalog.Domain;

/// <summary>A conta que decide se uma busca pode sair do servidor (SPEC-0014, seção 6).</summary>
public static class SearchQuota
{
    /// <summary>Até quanto tempo atrás uma busca enviada ainda pode contar: o dia de cota mais comprido, o do fim do horário de verão.</summary>
    public static readonly TimeSpan Memory = TimeSpan.FromHours(25);

    private const int MaxPerHour = 25;
    private const int MaxPerDay = 95;

    private static readonly TimeSpan Hour = TimeSpan.FromMinutes(60);
    private static readonly TimeZoneInfo QuotaZone = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");

    /// <summary>O dia de cota do instante: vira à meia-noite de <c>America/Los_Angeles</c>.</summary>
    public static DateOnly DayOf(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, QuotaZone).DateTime);

    /// <summary>Se a primeira tentativa de uma busca pode sair. O limite da comanda vem antes da cota do servidor.</summary>
    /// <param name="used">As buscas da comanda nesta noite: as respondidas e as que estão no ar.</param>
    /// <param name="limit">O limite do bar por comanda.</param>
    /// <param name="sent">Quando saiu cada busca do servidor, com as novas tentativas; ao menos as da última hora e as do dia de cota.</param>
    /// <param name="endedAt">Quando o fornecedor avisou pela última vez que a cota do dia acabou, ou nulo.</param>
    public static SearchVerdict Check(
        int used, int limit, IReadOnlyCollection<DateTimeOffset> sent, DateTimeOffset? endedAt, DateTimeOffset now)
    {
        if (used >= limit)
        {
            return SearchVerdict.ComandaLimitReached;
        }

        return CanSend(sent, endedAt, now) ? SearchVerdict.Allowed : SearchVerdict.QuotaEnded;
    }

    /// <summary>Se o servidor ainda pode enviar uma busca: é a conta da nova tentativa, que não gasta outra vez da comanda.</summary>
    public static bool CanSend(IReadOnlyCollection<DateTimeOffset> sent, DateTimeOffset? endedAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sent);

        var dayStart = StartOfDay(DayOf(now));
        return !(endedAt >= dayStart)
            && sent.Count(at => at > now - Hour) < MaxPerHour
            && sent.Count(at => at >= dayStart) < MaxPerDay;
    }

    // O horário de verão de lá muda às 02:00: a meia-noite existe uma vez só em todo dia.
    private static DateTimeOffset StartOfDay(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, QuotaZone.GetUtcOffset(midnight));
    }
}
