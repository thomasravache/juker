using System.Text;

namespace Juker.Web.Guest;

/// <summary>O que "Cantar esta" procura a partir do título de um clipe (SPEC-0017, seção 6).</summary>
internal static class KaraokeTitle
{
    // O mesmo limite do campo de busca.
    private const int MaxLength = 80;

    // Com menos, Buscar não procura nada.
    private const int MinLetters = 2;

    /// <summary>O título sem o que está entre parênteses ou colchetes. Se sobram menos de 2 letras ou números, o título inteiro.</summary>
    public static string Of(string title)
    {
        var clean = string.Join(' ', WithoutBrackets(title).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return Cut(clean.Count(char.IsLetterOrDigit) < MinLetters ? title : clean);
    }

    // Um trecho acaba no sinal que fecha o que o abriu, contando os iguais que se abrem dentro dele; sem ele, vai até o fim.
    private static string WithoutBrackets(string title)
    {
        var kept = new StringBuilder(title.Length);
        var (opening, closing, depth) = ('(', ')', 0);
        foreach (var symbol in title)
        {
            if (depth == 0 && symbol is ('(' or '['))
            {
                (opening, closing, depth) = (symbol, symbol == '(' ? ')' : ']', 1);
            }
            else if (depth == 0)
            {
                kept.Append(symbol);
            }
            else if (symbol == opening)
            {
                depth++;
            }
            else if (symbol == closing)
            {
                depth--;
            }
        }

        return kept.ToString();
    }

    // Um emoji ocupa duas posições: cortado no meio, deixaria de ser texto válido.
    private static string Cut(string text)
    {
        if (text.Length <= MaxLength)
        {
            return text;
        }

        return char.IsHighSurrogate(text[MaxLength - 1]) ? text[..(MaxLength - 1)] : text[..MaxLength];
    }
}
