#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0014): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Domain;

/// <summary>A conta que decide se uma busca pode sair do servidor (SPEC-0014, seção 6).</summary>
public static class SearchQuota
{
    /// <summary>O dia de cota do instante: vira à meia-noite de <c>America/Los_Angeles</c>.</summary>
    public static DateOnly DayOf(DateTimeOffset instant) => throw new NotImplementedException();

    /// <summary>Se a primeira tentativa de uma busca pode sair. O limite da comanda vem antes da cota do servidor.</summary>
    /// <param name="used">As buscas da comanda nesta noite: as respondidas e as que estão no ar.</param>
    /// <param name="limit">O limite do bar por comanda.</param>
    /// <param name="sent">Quando saiu cada busca do servidor, com as novas tentativas; ao menos as da última hora e as do dia de cota.</param>
    /// <param name="endedAt">Quando o fornecedor avisou pela última vez que a cota do dia acabou, ou nulo.</param>
    public static SearchVerdict Check(
        int used, int limit, IReadOnlyCollection<DateTimeOffset> sent, DateTimeOffset? endedAt, DateTimeOffset now) =>
        throw new NotImplementedException();

    /// <summary>Se o servidor ainda pode enviar uma busca: é a conta da nova tentativa, que não gasta outra vez da comanda.</summary>
    public static bool CanSend(IReadOnlyCollection<DateTimeOffset> sent, DateTimeOffset? endedAt, DateTimeOffset now) =>
        throw new NotImplementedException();
}
