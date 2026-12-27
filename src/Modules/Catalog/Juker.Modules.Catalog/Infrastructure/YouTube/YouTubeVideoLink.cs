using System.Text.RegularExpressions;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>O link que o cliente cola na tela Buscar (SPEC-0046, seção 6). O da planilha tem outra regra.</summary>
public static partial class YouTubeVideoLink
{
    private const int MaxLength = 500;

    /// <summary>O código de 11 caracteres do vídeo, ou nulo se o texto não é um link aceito. O endereço é só lido, nunca aberto.</summary>
    public static string? ReadId(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length > MaxLength)
        {
            return null;
        }

        var match = Link().Match(text.Trim());
        return match.Success ? match.Groups["id"].Value : null;
    }

    // O texto inteiro tem de ser o link, com a barra logo depois do site: porta, usuário ("www.youtube.com@evil.com") e
    // endereço parecido ("youtube.com.evil.com") não passam.
    [GeneratedRegex(
        """
        ^(?i:https?://)?
        (?:
            (?i:(?:www\.|m\.|music\.)?youtube\.com)/watch\?(?:[^\#\s]*?&)?v=
            (?<id>[A-Za-z0-9_-]{11})(?:[&\#]\S*)?
          |
            (?:(?i:(?:www\.|m\.|music\.)?youtube\.com)/shorts|(?i:youtu\.be))/
            (?<id>[A-Za-z0-9_-]{11})/?(?:[?\#]\S*)?
        )\z
        """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Link();
}
