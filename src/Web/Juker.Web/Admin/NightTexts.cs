#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0039): lança NotImplementedException até a implementação

namespace Juker.Web.Admin;

/// <summary>Os números do resumo como a página os escreve (SPEC-0039, seção 6).</summary>
public static class NightTexts
{
    /// <summary>Quantas comandas pediram, com a parte das que entraram: "2 (67% das que entraram)".</summary>
    public static string RequestingOf(int requesting, int entered) => throw new NotImplementedException();

    /// <summary>Um tempo escrito: "2 min 40 s". Zero é "Nenhum".</summary>
    public static string TimeOf(TimeSpan time) => throw new NotImplementedException();
}
