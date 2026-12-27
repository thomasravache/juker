#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0017): lança NotImplementedException até a implementação

namespace Juker.Modules.Catalog.Domain;

/// <summary>O texto que uma busca de karaokê manda para fora (SPEC-0017, seção 6).</summary>
public static class KaraokeText
{
    /// <summary>O texto com " karaokê" no fim, a não ser que já tenha essa palavra.</summary>
    /// <param name="text">O texto que a comanda digitou, já cortado por <see cref="SongSearch.Trim"/>.</param>
    public static string Of(string text) => throw new NotImplementedException();
}
