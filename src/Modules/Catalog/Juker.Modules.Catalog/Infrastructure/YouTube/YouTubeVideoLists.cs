using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>As playlists e os canais do YouTube, sem nenhuma busca (ADR-0024).</summary>
internal sealed class YouTubeVideoLists(YouTubeClient youtube) : IVideoLists
{
    // O máximo da API, por página e por chamada de vídeos.
    private const int PageSize = 50;

    // Páginas curtas ou que dão voltas nunca chegariam ao limite. Com o canal e 10 chamadas de vídeos, são 21 no máximo.
    private const int MaxPages = 10;

    public async Task<Result<IReadOnlyList<ListedVideo?>>> ReadAsync(string source, int limit, CancellationToken ct)
    {
        if (!youtube.HasKey)
        {
            return Result<IReadOnlyList<ListedVideo?>>.Failure(YouTubeErrors.KeyMissing);
        }

        if (VideoListLink.Read(source) is not { } list)
        {
            return Result<IReadOnlyList<ListedVideo?>>.Failure(YouTubeErrors.ListNotFound);
        }

        var playlist = list.Kind == VideoListKind.Playlist
            ? Result<string>.Success(list.Code)
            : await FindUploadsAsync(list, ct).ConfigureAwait(false);
        if (playlist.IsFailure)
        {
            return Result<IReadOnlyList<ListedVideo?>>.Failure(playlist.Error!);
        }

        var codes = await ReadCodesAsync(playlist.Value, limit, ct).ConfigureAwait(false);
        return codes.IsFailure
            ? Result<IReadOnlyList<ListedVideo?>>.Failure(codes.Error!)
            : await ReadVideosAsync(codes.Value, ct).ConfigureAwait(false);
    }

    // A playlist com os vídeos que o canal enviou, do mais novo para o mais antigo.
    private async Task<Result<string>> FindUploadsAsync(VideoList channel, CancellationToken ct)
    {
        var filter = channel.Kind == VideoListKind.ChannelById ? "id" : "forHandle";
        var answer = await youtube.GetAsync("channels", [("part", "contentDetails"), (filter, channel.Code)], ct).ConfigureAwait(false);
        if (answer.IsFailure)
        {
            return answer;
        }

        if (YouTubeJson.Read<ChannelsResponse>(answer.Value) is not { } response)
        {
            return Result<string>.Failure(YouTubeErrors.NoAnswer);
        }

        // Para canal que não existe, a API responde 200 sem items.
        if (response.Items is not [var found, ..])
        {
            return Result<string>.Failure(YouTubeErrors.ListNotFound);
        }

        return found?.ContentDetails?.RelatedPlaylists?.Uploads is { Length: > 0 } uploads
            ? Result<string>.Success(uploads)
            : Result<string>.Failure(YouTubeErrors.NoAnswer);
    }

    // Os códigos dos primeiros itens da playlist, sem repetição. O repetido conta no limite.
    private async Task<Result<IReadOnlyList<string>>> ReadCodesAsync(string playlist, int limit, CancellationToken ct)
    {
        var codes = new List<string>();
        string? next = null;
        for (var page = 0; page < MaxPages; page++)
        {
            List<(string, string)> parameters =
                [("part", "contentDetails"), ("playlistId", playlist), ("maxResults", $"{PageSize}")];
            if (next is not null)
            {
                parameters.Add(("pageToken", next));
            }

            var answer = await youtube.GetAsync("playlistItems", parameters, ct).ConfigureAwait(false);
            if (answer.IsFailure)
            {
                return Result<IReadOnlyList<string>>.Failure(answer.Error!);
            }

            var response = YouTubeJson.Read<PlaylistItemsResponse>(answer.Value);
            if (response?.Items is not { } items || items.Any(item => string.IsNullOrEmpty(item?.ContentDetails?.VideoId)))
            {
                return Result<IReadOnlyList<string>>.Failure(YouTubeErrors.NoAnswer);
            }

            codes.AddRange(items.Select(item => item!.ContentDetails!.VideoId!));
            next = response.NextPageToken;
            if (codes.Count >= limit || string.IsNullOrEmpty(next))
            {
                break;
            }
        }

        return Result<IReadOnlyList<string>>.Success([.. codes.Take(limit).Distinct(StringComparer.Ordinal)]);
    }

    private async Task<Result<IReadOnlyList<ListedVideo?>>> ReadVideosAsync(IReadOnlyList<string> codes, CancellationToken ct)
    {
        // A resposta pode vir em outra ordem e sem os vídeos removidos ou privados.
        var found = new Dictionary<string, ListedVideo>(StringComparer.Ordinal);
        foreach (var some in codes.Chunk(PageSize))
        {
            var answer = await youtube
                .GetAsync("videos", [("part", "snippet,contentDetails,status"), ("id", string.Join(',', some))], ct)
                .ConfigureAwait(false);
            if (answer.IsFailure)
            {
                return Result<IReadOnlyList<ListedVideo?>>.Failure(answer.Error!);
            }

            if (YouTubeVideos.Read(answer.Value) is not { } videos)
            {
                return Result<IReadOnlyList<ListedVideo?>>.Failure(YouTubeErrors.NoAnswer);
            }

            foreach (var video in videos)
            {
                found[video.Id] = video;
            }
        }

        return Result<IReadOnlyList<ListedVideo?>>.Success([.. codes.Select(code => found.GetValueOrDefault(code))]);
    }

    private sealed record ChannelsResponse(IReadOnlyList<Channel?>? Items);

    private sealed record Channel(ChannelDetails? ContentDetails);

    private sealed record ChannelDetails(RelatedPlaylists? RelatedPlaylists);

    private sealed record RelatedPlaylists(string? Uploads);

    private sealed record PlaylistItemsResponse(IReadOnlyList<PlaylistItem?>? Items, string? NextPageToken);

    private sealed record PlaylistItem(PlaylistItemDetails? ContentDetails);

    private sealed record PlaylistItemDetails(string? VideoId);
}
