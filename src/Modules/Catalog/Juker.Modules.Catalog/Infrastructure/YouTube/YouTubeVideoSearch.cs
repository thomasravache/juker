using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Videos;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>A busca do YouTube, uma página só (SPEC-0014, seção 6).</summary>
internal sealed class YouTubeVideoSearch(YouTubeClient youtube, TimeProvider time) : IVideoSearch
{
    private static readonly VideoSearchAnswer Failed = new(Videos: null);

    public bool IsConfigured => youtube.HasKey;

    public async Task<VideoSearchAnswer> SearchAsync(string text, Func<Task<bool>> mayRetry, CancellationToken ct)
    {
        // Um limite só para as duas chamadas.
        using var timeout = new CancellationTokenSource(YouTubeClient.Timeout, time);
        var found = await youtube
            .GetAsync(
                "search",
                [
                    ("part", "snippet"),
                    ("type", "video"),
                    ("videoEmbeddable", "true"),
                    ("regionCode", "BR"),
                    ("relevanceLanguage", "pt"),
                    ("maxResults", "20"),
                    ("q", text),
                ],
                mayRetry,
                timeout.Token,
                ct)
            .ConfigureAwait(false);
        if (found.IsFailure)
        {
            return new VideoSearchAnswer(Videos: null, QuotaEnded: found.Error == YouTubeErrors.QuotaExceeded);
        }

        if (YouTubeJson.Read<SearchResponse>(found.Value)?.Items is not { } items)
        {
            return Failed;
        }

        // Só vídeos foram pedidos: item sem o código de um não tem o que tocar.
        var codes = items.Select(item => item?.Id?.VideoId).Where(code => !string.IsNullOrEmpty(code)).Distinct(StringComparer.Ordinal).ToList();
        if (codes.Count == 0)
        {
            return new VideoSearchAnswer([]);
        }

        var listed = await youtube
            .GetAsync(
                "videos",
                [("part", "snippet,contentDetails,status"), ("id", string.Join(',', codes))],
                static () => Task.FromResult(true),
                timeout.Token,
                ct)
            .ConfigureAwait(false);
        if (listed.IsFailure || YouTubeVideos.Read(listed.Value) is not { } videos)
        {
            return Failed;
        }

        // A resposta pode vir em outra ordem e sem os vídeos removidos.
        var byCode = videos.DistinctBy(video => video.Id, StringComparer.Ordinal).ToDictionary(video => video.Id, StringComparer.Ordinal);
        return new VideoSearchAnswer([.. codes.Select(code => byCode.GetValueOrDefault(code!)).OfType<ListedVideo>()]);
    }

    private sealed record SearchResponse(IReadOnlyList<SearchItem?>? Items);

    private sealed record SearchItem(SearchItemId? Id);

    private sealed record SearchItemId(string? VideoId);
}
