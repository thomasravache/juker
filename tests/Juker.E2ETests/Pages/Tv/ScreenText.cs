namespace Juker.E2ETests.Pages.Tv;

/// <summary>Um texto à vista na tela, medido em pixels.</summary>
/// <param name="Text">As letras que a pessoa lê.</param>
/// <param name="FontSize">O tamanho da letra.</param>
/// <param name="IsInside">Se cabe inteiro na tela.</param>
internal sealed record ScreenText(string Text, double FontSize, bool IsInside);
