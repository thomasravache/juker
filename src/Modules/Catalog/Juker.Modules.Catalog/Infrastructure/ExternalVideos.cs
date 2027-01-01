using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Infrastructure;

/// <summary>Os vídeos que o fornecedor deu, por uma busca ou por um link, no catálogo.</summary>
internal sealed class ExternalVideos(CatalogDbContext db, IIdGenerator ids, TimeProvider time)
{
    /// <summary>
    /// A música deste vídeo como o bar da requisição a vê, se os dados dela ainda valem: a importada sempre, e a de fora até
    /// vencer. Nula se o fornecedor tem de ser consultado.
    /// </summary>
    public Task<KnownSong?> FindKnownAsync(string code, CancellationToken ct)
    {
        var oldest = time.GetUtcNow() - Media.ExternalValidity;
        return db.Songs
            .Where(song => song.Item.ExternalId == code
                && db.Media.Any(media => media.Id == song.Item.MediaId && (!media.IsExternal || media.ImportedAt >= oldest)))
            .SingleOrDefaultAsync(ct);
    }

    /// <summary>
    /// Põe os vídeos no catálogo ou renova os que ele já tem, e devolve as músicas na mesma ordem. Quem chama está numa transação,
    /// já com a vez de <see cref="CatalogDbContext.WaitForOtherImportsAsync"/>, e grava.
    /// </summary>
    public async Task<Guid[]> PutAsync(IReadOnlyList<ListedVideo> videos, DateTimeOffset now, CancellationToken ct)
    {
        var codes = videos.Select(video => video.Id).ToList();
        var known = await db.Media
            .Where(media => codes.Contains(media.ExternalId))
            .ToDictionaryAsync(media => media.ExternalId, StringComparer.Ordinal, ct)
            .ConfigureAwait(false);
        var mediaIds = new List<Guid>(videos.Count);
        foreach (var video in videos)
        {
            if (!known.TryGetValue(video.Id, out var media))
            {
                media = Media.FromSearch(ids.NewId(), video.Id);
                db.Media.Add(media);
            }

            media.Refresh(video.Title, video.Channel, video.Duration!.Value, now);
            mediaIds.Add(media.Id);
        }

        return [.. mediaIds];
    }
}
