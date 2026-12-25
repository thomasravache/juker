namespace Juker.Infrastructure.Jobs;

/// <summary>O horário das tarefas diárias: 05:15 de <c>America/Sao_Paulo</c>.</summary>
public static class DailySchedule
{
    private static readonly TimeSpan TimeOfDay = new(5, 15, 0);

    /// <summary>O primeiro 05:15 depois de <paramref name="now"/>; às 05:15 em ponto, o do dia seguinte.</summary>
    public static DateTimeOffset Next(DateTimeOffset now)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        var next = local.Date + TimeOfDay;
        if (next <= local)
        {
            next = next.AddDays(1);
        }

        return new DateTimeOffset(next, zone.GetUtcOffset(next));
    }
}
