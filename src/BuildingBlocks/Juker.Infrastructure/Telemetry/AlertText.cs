namespace Juker.Infrastructure.Telemetry;

internal static class AlertText
{
    /// <summary>Os minutos inteiros que se completaram entre os dois instantes.</summary>
    public static int Minutes(DateTimeOffset since, DateTimeOffset now) => (int)(now - since).TotalMinutes;
}
