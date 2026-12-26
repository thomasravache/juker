using System.Text.RegularExpressions;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>O texto de <c>--source</c>: link de playlist, link de canal ou <c>@nome</c> (SPEC-0016, seção 6).</summary>
public static partial class VideoListLink
{
    /// <summary>A lista que o texto aponta, ou nulo se ele não serve. O endereço é só lido, nunca aberto.</summary>
    public static VideoList? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var groups = NameOrLink().Match(text).Groups;
        return groups["playlist"] is { Success: true } playlist ? new VideoList(VideoListKind.Playlist, playlist.Value)
            : groups["channel"] is { Success: true } channel ? new VideoList(VideoListKind.ChannelById, channel.Value)
            : groups["name"] is { Success: true } name ? new VideoList(VideoListKind.ChannelByName, Uri.UnescapeDataString(name.Value))
            : null;
    }

    // Os mesmos endereços do VideoLink, também presos ao começo do texto e com a barra depois do site. O nome do canal pode
    // ter acento, que no link copiado do navegador vem como "%C3%A3".
    [GeneratedRegex(
        """
        ^(?:
            (?<name>@[\p{L}\p{M}\p{N}_.·-]+)\z
          |
            (?i:https?://)?
            (?:
                (?i:(?:www\.|m\.|music\.)?youtube\.com)/
                (?:
                    (?:playlist|watch)\?(?:[^\#]*?&)?list=(?<playlist>[A-Za-z0-9_-]+)(?=[&\#]|\z)
                  |
                    channel/(?<channel>[A-Za-z0-9_-]+)(?=[/?\#]|\z)
                  |
                    (?<name>@[\p{L}\p{M}\p{N}_.·%-]+)(?=[/?\#]|\z)
                )
              |
                (?i:youtu\.be)/[A-Za-z0-9_-]{11}\?(?:[^\#]*?&)?list=(?<playlist>[A-Za-z0-9_-]+)(?=[&\#]|\z)
            )
        )
        """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex NameOrLink();
}
