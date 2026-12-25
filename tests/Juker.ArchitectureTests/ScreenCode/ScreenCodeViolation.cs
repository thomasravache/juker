namespace Juker.ArchitectureTests.ScreenCode;

/// <summary>Código proibido numa tela.</summary>
/// <param name="File">Caminho completo do arquivo.</param>
/// <param name="Line">Linha (a partir de 1).</param>
/// <param name="Match">Trecho encontrado (ex.: <c>@rendermode</c>, <c>outerHTML</c>).</param>
public sealed record ScreenCodeViolation(string File, int Line, string Match);
