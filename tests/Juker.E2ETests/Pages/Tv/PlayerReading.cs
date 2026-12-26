namespace Juker.E2ETests.Pages.Tv;

/// <summary>O que os métodos do player respondem à página, com o vídeo tirado do endereço.</summary>
internal sealed record PlayerReading(int State, double? Position, string? VideoId);
