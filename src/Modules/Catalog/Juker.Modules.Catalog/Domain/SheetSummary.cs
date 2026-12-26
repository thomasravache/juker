using System.Globalization;

namespace Juker.Modules.Catalog.Domain;

/// <summary>A conta do que entrou na planilha e do que ficou de fora (SPEC-0016, seção 6).</summary>
public static class SheetSummary
{
    /// <summary>A frase da conta.</summary>
    /// <param name="written">Quantas músicas foram escritas.</param>
    /// <param name="leftOut">Quantos vídeos ficaram de fora por motivo. Motivo com zero não aparece.</param>
    public static string Text(int written, IReadOnlyDictionary<LeftOutReason, int> leftOut)
    {
        ArgumentNullException.ThrowIfNull(leftOut);

        var songs = written == 1 ? "Escrita 1 música." : string.Create(CultureInfo.InvariantCulture, $"Escritas {written} músicas.");
        var total = leftOut.Values.Sum();
        if (total == 0)
        {
            return songs;
        }

        // No empate vale a ordem da tabela, que é a do enum.
        var reasons = leftOut
            .Where(reason => reason.Value > 0)
            .OrderByDescending(reason => reason.Value)
            .ThenBy(reason => reason.Key)
            .Select(reason => string.Create(CultureInfo.InvariantCulture, $"{reason.Value} {Name(reason.Key, reason.Value)}"));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{songs} {(total == 1 ? "Ficou" : "Ficaram")} de fora {total}: {string.Join(", ", reasons)}.");
    }

    private static string Name(LeftOutReason reason, int videos) => reason switch
    {
        LeftOutReason.Private => videos == 1 ? "privada" : "privadas",
        LeftOutReason.NotPlayableOutside => "sem permissão de tocar fora do YouTube",
        LeftOutReason.BlockedInBrazil => videos == 1 ? "bloqueada no Brasil" : "bloqueadas no Brasil",
        LeftOutReason.MadeForKids => videos == 1 ? "feita para crianças" : "feitas para crianças",
        LeftOutReason.LiveNow => "ao vivo agora",
        LeftOutReason.TooLong => "acima de 10 min",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Motivo sem texto."),
    };
}
