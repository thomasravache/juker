namespace Juker.Web.UnitTests.Tv;

/// <summary>O que o player diz de um vídeo: um estado com a posição, ou um erro.</summary>
internal sealed record TvReport(string VideoId, string? Status, double Position = 0, string? Failure = null);
