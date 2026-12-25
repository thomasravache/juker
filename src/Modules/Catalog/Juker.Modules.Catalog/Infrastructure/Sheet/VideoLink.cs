using System.Text.RegularExpressions;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>A coluna do vídeo na planilha: o código sozinho ou um link (SPEC-0015, seção 6).</summary>
public static partial class VideoLink
{
    /// <summary>O código de 11 caracteres do vídeo, ou nulo se o texto não serve.</summary>
    public static string? ReadId(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var match = IdOrLink().Match(text);
        return match.Success ? match.Groups["id"].Value : null;
    }

    // Presa ao começo do texto e com a barra depois do site: um endereço parecido ("youtube.com.evil.com",
    // "www.youtube.com@evil.com") não passa. No link, o que vem depois do código é ignorado.
    [GeneratedRegex(
        """
        ^(?:
            (?<id>[A-Za-z0-9_-]{11})\z
          |
            (?i:https?://)?
            (?:
                (?i:(?:www\.|m\.|music\.)?youtube\.com)/(?:watch\?(?:[^\#]*?&)?v=|shorts/)
              |
                (?i:youtu\.be)/
            )
            (?<id>[A-Za-z0-9_-]{11})(?![A-Za-z0-9_-])
        )
        """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex IdOrLink();
}
