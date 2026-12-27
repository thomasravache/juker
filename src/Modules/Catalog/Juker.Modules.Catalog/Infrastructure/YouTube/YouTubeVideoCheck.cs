using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>A conferência dos vídeos do catálogo no YouTube (SPEC-0038, seção 6).</summary>
internal sealed class YouTubeVideoCheck(YouTubeClient youtube) : IVideoCheck
{
    public Error? SetupError => youtube.HasKey ? null : YouTubeErrors.KeyMissing;

    public async Task<Result<IReadOnlyList<ListedVideo>>> ReadAsync(IEnumerable<string> codes, CancellationToken ct)
    {
        var answer = await youtube
            .GetAsync("videos", [("part", "snippet,contentDetails,status"), ("id", string.Join(',', codes))], ct)
            .ConfigureAwait(false);
        if (answer.IsFailure)
        {
            // Aqui não há playlist nem canal para não achar.
            return Result<IReadOnlyList<ListedVideo>>.Failure(
                answer.Error == YouTubeErrors.ListNotFound ? YouTubeErrors.NoAnswer : answer.Error!);
        }

        return YouTubeVideos.ReadWithMissing(answer.Value) is { } videos
            ? Result<IReadOnlyList<ListedVideo>>.Success(videos)
            : Result<IReadOnlyList<ListedVideo>>.Failure(YouTubeErrors.NoAnswer);
    }
}
