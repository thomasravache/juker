using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Infrastructure;

/// <summary>O fornecedor dos vídeos, o YouTube (ADR-0024).</summary>
internal static class VideoProvider
{
    public const string Name = "youtube";

    /// <summary>A música com o endereço da miniatura, que sai do código do vídeo.</summary>
    public static MediaItem WithThumbnail(this MediaItem item) =>
        item with { Thumbnail = new Uri($"https://i.ytimg.com/vi_webp/{item.ExternalId}/mqdefault.webp") };
}
