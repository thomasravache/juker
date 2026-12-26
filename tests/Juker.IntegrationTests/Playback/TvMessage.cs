namespace Juker.IntegrationTests.Playback;

/// <summary>O corpo de uma batida, com os seis campos e os nomes da seção 6 da SPEC-0020.</summary>
internal sealed record TvMessage(
    Guid? Playing = null, string State = "idle", double Position = 0, double Played = 0, string? Failure = null, string? Problem = null);
