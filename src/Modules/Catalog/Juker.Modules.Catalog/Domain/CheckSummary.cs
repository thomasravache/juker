#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0038): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Domain;

/// <summary>A frase da conferência, no comando e no log (SPEC-0038, seção 6).</summary>
public static class CheckSummary
{
    public static string Text(CheckCount count) => throw new NotImplementedException();
}
