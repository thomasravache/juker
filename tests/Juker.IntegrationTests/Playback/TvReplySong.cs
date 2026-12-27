namespace Juker.IntegrationTests.Playback;

/// <summary>Uma música da resposta. As próximas e as da reserva só têm parte dos campos.</summary>
internal sealed record TvReplySong(
    Guid? RequestId, string? Provider, string? ExternalId, string Title, string Artist, string? Kind, int? Comanda, double? StartAt, int? Score = null);
