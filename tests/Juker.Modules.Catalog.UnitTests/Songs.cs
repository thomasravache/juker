using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>Músicas para a busca, sem o que ela não olha.</summary>
internal static class Songs
{
    public static MediaItem Song(string title, string artist, MediaKind kind = MediaKind.Clip, string videoId = "aaaaaaaaaaa") => new()
    {
        MediaId = Guid.NewGuid(),
        Provider = "youtube",
        ExternalId = videoId,
        Title = title,
        Artist = artist,
        Kind = kind,
        Duration = TimeSpan.FromMinutes(4),
        Playable = true,
    };
}
