#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0016): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Domain;

/// <summary>A conta do que entrou na planilha e do que ficou de fora (SPEC-0016, seção 6).</summary>
public static class SheetSummary
{
    /// <summary>A frase da conta.</summary>
    /// <param name="written">Quantas músicas foram escritas.</param>
    /// <param name="leftOut">Quantos vídeos ficaram de fora por motivo. Motivo com zero não aparece.</param>
    public static string Text(int written, IReadOnlyDictionary<LeftOutReason, int> leftOut) => throw new NotImplementedException();
}
