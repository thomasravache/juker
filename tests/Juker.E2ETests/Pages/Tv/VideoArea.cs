namespace Juker.E2ETests.Pages.Tv;

/// <summary>O lugar do vídeo na tela.</summary>
/// <param name="WidthShare">A parte da largura da tela que ele ocupa, de 0 a 1.</param>
/// <param name="IsInside">Se cabe inteiro na tela.</param>
/// <param name="CoveredBy">O que <c>elementFromPoint</c> achou por cima dele.</param>
internal sealed record VideoArea(double WidthShare, bool IsInside, string[] CoveredBy);
