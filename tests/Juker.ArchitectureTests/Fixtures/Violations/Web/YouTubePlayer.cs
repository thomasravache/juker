namespace Juker.Web.Client.Tv.YouTube;

/// <summary>ARQ-07: tipo YouTube no Web; o player da TV é JavaScript (ADR-0020).</summary>
public sealed class YouTubePlayer
{
    public string VideoId { get; init; } = string.Empty;
}
