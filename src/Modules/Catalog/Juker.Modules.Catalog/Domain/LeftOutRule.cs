#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0016): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Domain;

/// <summary>A regra do que fica fora da planilha (SPEC-0016, seção 6).</summary>
public static class LeftOutRule
{
    /// <summary>O primeiro motivo que vale para o vídeo, ou nulo se ele entra.</summary>
    /// <param name="video">O vídeo, ou nulo se a fonte não o devolveu.</param>
    public static LeftOutReason? Find(ListedVideo? video) => throw new NotImplementedException();
}
