#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0014): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Domain;

/// <summary>O filtro dos vídeos que vêm de uma busca fora do catálogo (SPEC-0014, seção 6).</summary>
public static class ExternalFilter
{
    /// <summary>Se o vídeo pode tocar num bar. A duração máxima e o veto são de cada bar e ficam para a leitura.</summary>
    public static bool Allows(ListedVideo video) => throw new NotImplementedException();
}
