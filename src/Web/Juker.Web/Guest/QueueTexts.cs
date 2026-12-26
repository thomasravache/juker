using Juker.Modules.Queue.Contracts;

namespace Juker.Web.Guest;

/// <summary>Os textos da tela Fila que dependem de conta: a previsão e o que houve com cada pedido (SPEC-0024, seção 6).</summary>
internal static class QueueTexts
{
    private const int MinutesInHour = 60;
    private const int HourStep = 10;

    private static readonly TimeSpan LongestForecast = TimeSpan.FromMinutes(90);

    /// <summary>Quando a música deve tocar, com este tempo até ela. Arredonda para cima.</summary>
    public static string Forecast(TimeSpan ahead) => ahead > LongestForecast
        ? "A fila está longa: mais de 1 h 30 de espera."
        : $"Deve tocar em cerca de {Round(Math.Max(1, (int)Math.Ceiling(ahead.TotalMinutes)))}.";

    /// <summary>Como o pedido acabou, com a hora no fuso do bar.</summary>
    public static string Ending(FinishedItem finished, string timeZoneId)
    {
        switch (finished.Reason)
        {
            case FinishReason.Played:
                var local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(finished.FinishedAt, timeZoneId);
                return $"Tocou às {local.Hour}h{local.Minute:00}.";
            case FinishReason.Skipped:
                return "O bar pulou.";
            case FinishReason.Removed:
                return "O bar tirou.";
            case FinishReason.Failed:
                return "O vídeo não tocou. Pode pedir outra.";
            default:
                throw new ArgumentOutOfRangeException(nameof(finished), finished.Reason, "Fim de pedido sem texto na SPEC-0024.");
        }
    }

    private static string Round(int minutes)
    {
        if (minutes < MinutesInHour)
        {
            return $"{minutes} min";
        }

        var (hours, rest) = Math.DivRem((minutes + HourStep - 1) / HourStep * HourStep, MinutesInHour);
        return rest == 0 ? $"{hours} h" : $"{hours} h {rest}";
    }
}
