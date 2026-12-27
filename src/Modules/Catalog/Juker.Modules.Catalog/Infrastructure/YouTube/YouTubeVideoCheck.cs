using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>A conferência dos vídeos do catálogo no YouTube (SPEC-0038, seção 6).</summary>
internal sealed class YouTubeVideoCheck(YouTubeClient youtube) : IVideoCheck
{
    public Error? SetupError => youtube.HasKey ? null : YouTubeErrors.KeyMissing;

    public Error NoAnswer => YouTubeErrors.NoAnswer;

    public async Task<Result<CheckAnswer>> ReadAsync(IEnumerable<string> codes, CancellationToken ct)
    {
        var answer = await youtube
            .GetAsync("videos", [("part", "snippet,contentDetails,status"), ("id", string.Join(',', codes))], ct)
            .ConfigureAwait(false);
        if (answer.IsFailure)
        {
            // Aqui não há playlist nem canal para não achar.
            return Result<CheckAnswer>.Failure(answer.Error == YouTubeErrors.ListNotFound ? NoAnswer : answer.Error!);
        }

        return YouTubeVideos.ReadCheck(answer.Value) is { } videos
            ? Result<CheckAnswer>.Success(videos)
            : Result<CheckAnswer>.Failure(NoAnswer);
    }
}
