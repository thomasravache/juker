namespace Juker.Web.UnitTests.Tv;

/// <summary>A resposta de uma batida, com os nomes da SPEC-0020. O IT-01 e o IT-02 usam a da rota de verdade.</summary>
internal sealed record TvAnswer
{
    public string Venue { get; init; } = "Bar do Rock";

    public CurrentSong? Now { get; init; }

    public IReadOnlyList<NextSong> Next { get; init; } = [];

    public bool Paused { get; init; }

    public bool Accepting { get; init; } = true;

    public int? RetryIn { get; init; }

    public string Code { get; init; } = "4821";

    public string Address { get; init; } = "juker.exemplo/b/rock";

    public string QrUrl { get; init; } = "/api/v1/tv/qr.svg?v=9f2c01ab";

    public IReadOnlyList<ReserveSong> Reserve { get; init; } = [];

    public string Version { get; init; } = "3b1f0c77a2d94e10";

    /// <summary>A resposta que manda tocar esta música.</summary>
    public static TvAnswer Playing(TvSong song, double startAt = 0) => new() { Now = CurrentSong.Of(song, song.RequestId, startAt) };

    internal sealed record CurrentSong(
        string RequestId, string Provider, string ExternalId, string Title, string Artist, string Kind, int? Comanda, double StartAt)
    {
        public static CurrentSong Of(TvSong song, string requestId, double startAt) =>
            new(requestId, "youtube", song.VideoId, song.Title, song.Artist, "clip", song.Comanda, startAt);
    }

    internal sealed record NextSong(string Title, string Artist, int? Comanda, int Score = 0);

    internal sealed record ReserveSong(string Provider, string ExternalId, string Title, string Artist);
}
