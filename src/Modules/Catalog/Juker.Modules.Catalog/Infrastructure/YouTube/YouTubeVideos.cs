using System.Xml;
using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>A resposta do <c>videos.list</c> (SPEC-0016, seção 6).</summary>
public static class YouTubeVideos
{
    private const string Brazil = "BR";

    /// <summary>Os vídeos da resposta, na ordem dela, ou nulo se o texto não é o JSON esperado.</summary>
    public static IReadOnlyList<ListedVideo>? Read(string json)
    {
        if (YouTubeJson.Read<Response>(json)?.Items is not { } items)
        {
            return null;
        }

        var videos = new List<ListedVideo>(items.Count);
        foreach (var item in items)
        {
            if (ToVideo(item) is not { } video)
            {
                return null;
            }

            videos.Add(video);
        }

        return videos;
    }

    private static ListedVideo? ToVideo(Item? item)
    {
        if (item is not { Id: { Length: > 0 } id, Snippet: { Title: { } title, ChannelTitle: { } channel } snippet }
            || !TryReadDuration(item.ContentDetails?.Duration, out var duration))
        {
            return null;
        }

        return new ListedVideo
        {
            Id = id,
            Title = WithoutNull(title),
            Channel = WithoutNull(channel),
            Duration = duration,
            IsPrivate = item.Status?.PrivacyStatus is "private",
            IsEmbeddable = item.Status?.Embeddable is true,
            IsAgeRestricted = item.ContentDetails?.ContentRating?.YtRating is "ytAgeRestricted",
            IsBlockedInBrazil = item.ContentDetails?.RegionRestriction is { } region
                && (region.Blocked?.Contains(Brazil, StringComparer.Ordinal) is true
                    || region.Allowed?.Contains(Brazil, StringComparer.Ordinal) is false),
            IsMadeForKids = item.Status?.MadeForKids is true,
            IsLiveNow = snippet.LiveBroadcastContent is "live" or "upcoming",
        };
    }

    // O Postgres não guarda o caractere nulo.
    private static string WithoutNull(string text) => text.Replace('\0', ' ');

    // Sem duração não é erro: é uma transmissão que ainda não acabou.
    private static bool TryReadDuration(string? text, out TimeSpan? duration)
    {
        duration = null;
        if (text is null)
        {
            return true;
        }

        try
        {
            duration = XmlConvert.ToTimeSpan(text);
            return true;
        }
        catch (Exception exception) when (exception is FormatException or OverflowException)
        {
            return false;
        }
    }

    private sealed record Response(IReadOnlyList<Item?>? Items);

    private sealed record Item(string? Id, Snippet? Snippet, ContentDetails? ContentDetails, Status? Status);

    private sealed record Snippet(string? Title, string? ChannelTitle, string? LiveBroadcastContent);

    private sealed record ContentDetails(string? Duration, ContentRating? ContentRating, RegionRestriction? RegionRestriction);

    private sealed record ContentRating(string? YtRating);

    private sealed record RegionRestriction(IReadOnlyList<string>? Allowed, IReadOnlyList<string>? Blocked);

    private sealed record Status(string? PrivacyStatus, bool? Embeddable, bool? MadeForKids);
}
