using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>O vídeo de um link colado, pela mesma consulta da conferência do catálogo (SPEC-0046, seção 6).</summary>
internal sealed class YouTubeVideoLookup(IVideoCheck videos) : IVideoLookup
{
    public string? ReadId(string link) => YouTubeVideoLink.ReadId(link);

    public async Task<Result<ListedVideo?>> FindAsync(string code, CancellationToken ct)
    {
        string[] codes = [code];
        var read = await videos.ReadAsync(codes, ct).ConfigureAwait(false);
        if (read.IsFailure)
        {
            return Result<ListedVideo?>.Failure(read.Error!);
        }

        var answer = read.Value.For(codes);
        return answer.IsUsable
            ? Result<ListedVideo?>.Success(answer.Videos is [var video, ..] ? video : null)
            : Result<ListedVideo?>.Failure(videos.NoAnswer);
    }
}
