using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Playback.Features.Sync;

/// <summary>A resposta de uma batida (SPEC-0020, seção 6). O JavaScript da TV lê estes nomes.</summary>
internal sealed record SyncReply
{
    public required string Venue { get; init; }

    public required CurrentSong? Now { get; init; }

    public required IReadOnlyList<NextSong> Next { get; init; }

    public required bool Paused { get; init; }

    public required bool Accepting { get; init; }

    public required int? RetryIn { get; init; }

    public required string Code { get; init; }

    public required string Address { get; init; }

    public required string QrUrl { get; init; }

    public required IReadOnlyList<ReserveSong> Reserve { get; init; }

    public required string Version { get; init; }

    /// <summary>Só o nome: o código da TV não pode ir para o log.</summary>
    public override string ToString() => nameof(SyncReply);

    internal sealed record CurrentSong(
        Guid RequestId, string Provider, string ExternalId, string Title, string Artist, MediaKind Kind, int? Comanda, double StartAt);

    internal sealed record NextSong(string Title, string Artist, int? Comanda, int Score);

    internal sealed record ReserveSong(string Provider, string ExternalId, string Title, string Artist);
}
