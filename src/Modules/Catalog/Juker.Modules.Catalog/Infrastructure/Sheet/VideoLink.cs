#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0015): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>A coluna do vídeo na planilha: o código sozinho ou um link (SPEC-0015, seção 6).</summary>
public static class VideoLink
{
    /// <summary>O código de 11 caracteres do vídeo, ou nulo se o texto não serve.</summary>
    public static string? ReadId(string text) => throw new NotImplementedException();
}
