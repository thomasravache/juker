namespace Juker.TestKit.E2E;

/// <summary>Quanto falta para uma hora de <c>America/Sao_Paulo</c>, e a noite do E2E, que começa às 20:00 (SPEC-0031 e SPEC-0036).</summary>
internal static class NightClock
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static readonly TimeOnly NightStart = new(20, 0);

    /// <summary>Segundos de <paramref name="now"/> até as próximas 20:00 de São Paulo, arredondados para cima.</summary>
    public static int SecondsUntilNight(DateTimeOffset now) => SecondsUntil(NightStart, now);

    /// <summary>Segundos de <paramref name="now"/> até a próxima vez em que forem essas horas em São Paulo, arredondados para cima.</summary>
    public static int SecondsUntil(TimeOnly time, DateTimeOffset now)
    {
        var wait = time.ToTimeSpan() - TimeZoneInfo.ConvertTime(now, SaoPaulo).TimeOfDay;
        if (wait < TimeSpan.Zero)
        {
            wait += TimeSpan.FromDays(1);
        }

        return (int)Math.Ceiling(wait.TotalSeconds);
    }

    /// <summary>Adianta o relógio do servidor pelo que falta no <paramref name="machineClock"/>; se não falta nada, não chama.</summary>
    public static async Task AdvanceToNightAsync(TestControlClient control, TimeProvider machineClock)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(machineClock);

        var seconds = SecondsUntilNight(machineClock.GetUtcNow());
        if (seconds > 0)
        {
            await control.AdvanceClockAsync(TimeSpan.FromSeconds(seconds));
        }
    }
}
