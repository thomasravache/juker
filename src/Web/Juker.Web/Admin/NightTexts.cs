using System.Globalization;

namespace Juker.Web.Admin;

/// <summary>Os números do resumo como a página os escreve (SPEC-0039, seção 6).</summary>
public static class NightTexts
{
    /// <summary>Quantas comandas pediram, com a parte das que entraram: "2 (67% das que entraram)".</summary>
    public static string RequestingOf(int requesting, int entered)
    {
        if (entered == 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{requesting}");
        }

        // Em números inteiros, com meio para cima. Quem pediu pode passar de quem entrou se as entradas foram apagadas.
        var percent = Math.Min(100, ((200 * requesting) + entered) / (2 * entered));
        return string.Create(CultureInfo.InvariantCulture, $"{requesting} ({percent}% das que entraram)");
    }

    /// <summary>Um tempo escrito: "2 min 40 s". Zero é "Nenhum".</summary>
    public static string TimeOf(TimeSpan time)
    {
        var (hours, minutes, seconds) = ((int)time.TotalHours, time.Minutes, time.Seconds);

        // A partir de 1 h, os segundos não aparecem.
        (int Number, string Unit)[] parts = hours > 0 ? [(hours, "h"), (minutes, "min")] : [(minutes, "min"), (seconds, "s")];
        var text = string.Join(
            ' ', parts.Where(part => part.Number > 0).Select(part => string.Create(CultureInfo.InvariantCulture, $"{part.Number} {part.Unit}")));
        return text.Length == 0 ? "Nenhum" : text;
    }
}
