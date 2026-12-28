#pragma warning disable MA0025 // Esqueleto da SPEC-0043: Problems lança NotImplementedException até a implementação
namespace Juker.CiTests.Pilot;

/// <summary>Lê o <c>docs/piloto/teste-da-tv.md</c>, que uma pessoa preenche, e diz o que falta ou está errado (SPEC-0043).</summary>
internal static class TvTestReport
{
    /// <summary>
    /// Os problemas do documento, na ordem dele; vazio quando está pronto. Cada parte errada gera um problema só, em
    /// português simples, que a cita como está escrita no documento: <c>Data:</c> e as outras linhas do começo,
    /// <c>pergunta 3</c> com <c>Resposta:</c> ou <c>Medida</c>, ou <c>Decisão</c>.
    /// </summary>
    public static IReadOnlyList<string> Problems(string markdown) => throw new NotImplementedException();
}
