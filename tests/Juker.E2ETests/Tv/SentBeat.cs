namespace Juker.E2ETests.Tv;

/// <summary>O corpo de uma batida que a página mandou.</summary>
internal sealed record SentBeat(Guid? Playing, string State, double Position, double Played, string? Failure, string? Problem);
