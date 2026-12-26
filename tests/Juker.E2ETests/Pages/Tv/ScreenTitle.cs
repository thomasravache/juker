namespace Juker.E2ETests.Pages.Tv;

/// <summary>Um título de música à vista.</summary>
/// <param name="FontSize">O tamanho da letra, em pixels.</param>
/// <param name="Lines">Quantas linhas aparecem.</param>
/// <param name="IsCut">Se sobrou texto, que a tela corta.</param>
/// <param name="HasEllipsis">Se o corte tem reticências.</param>
internal sealed record ScreenTitle(double FontSize, double Lines, bool IsCut, bool HasEllipsis);
