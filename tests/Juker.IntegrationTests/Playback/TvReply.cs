namespace Juker.IntegrationTests.Playback;

/// <summary>A resposta de uma batida. O CT-01 confere os nomes e os tipos; aqui ela só é lida.</summary>
internal sealed record TvReply
{
    public required string Venue { get; init; }

    public required TvReplySong? Now { get; init; }

    public required IReadOnlyList<TvReplySong> Next { get; init; }

    public required bool Paused { get; init; }

    public required bool Accepting { get; init; }

    public required int? RetryIn { get; init; }

    public required string Code { get; init; }

    public required string Address { get; init; }

    public required string QrUrl { get; init; }

    public required IReadOnlyList<TvReplySong> Reserve { get; init; }

    public required string Version { get; init; }

    /// <summary>O corpo como chegou, para comparar duas respostas inteiras.</summary>
    public string Text { get; init; } = "";
}
