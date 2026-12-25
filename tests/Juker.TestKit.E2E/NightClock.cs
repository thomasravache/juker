namespace Juker.TestKit.E2E;

/// <summary>Leva o relógio do servidor do E2E às próximas 20:00 de <c>America/Sao_Paulo</c> (SPEC-0031, seção 6).</summary>
internal static class NightClock
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static readonly TimeSpan NightStart = TimeSpan.FromHours(20);

    /// <summary>Segundos de <paramref name="now"/> até as próximas 20:00 de São Paulo, arredondados para cima.</summary>
    public static int SecondsUntilNight(DateTimeOffset now)
    {
        var timeOfDay = TimeZoneInfo.ConvertTime(now, SaoPaulo).TimeOfDay;
        var wait = NightStart - timeOfDay;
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
