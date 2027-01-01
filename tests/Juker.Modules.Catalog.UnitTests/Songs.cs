using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Venues.Contracts;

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

    /// <summary>A música como a regra do pedido a recebe: do catálogo e sem gênero, se o teste não diz outra coisa.</summary>
    public static KnownSong Known(MediaItem item, Genres genres = Genres.None, bool isExternal = false) =>
        new() { Item = item, Genres = genres, IsExternal = isExternal };
}
