using System.Globalization;
using System.Text;

namespace Juker.Modules.Catalog.Domain;

/// <summary>Texto para comparar: o que a pessoa digitou com o que está no catálogo ou na planilha.</summary>
internal static class PlainText
{
    /// <summary>O texto sem acento e em minúsculas.</summary>
    public static string Of(string text)
    {
        if (Ascii.IsValid(text))
        {
            return text.ToLowerInvariant();
        }

        // Separado da letra, o acento é um caractere à parte.
        var plain = new StringBuilder(text.Length);
        foreach (var symbol in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(symbol) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark))
            {
                plain.Append(char.ToLowerInvariant(symbol));
            }
        }

        return plain.ToString();
    }
}
