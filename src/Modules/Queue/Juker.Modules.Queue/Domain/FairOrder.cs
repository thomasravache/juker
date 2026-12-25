#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0018): lança NotImplementedException até a implementação
namespace Juker.Modules.Queue.Domain;

/// <summary>A ordem justa: a próxima é sempre da comanda que está há mais tempo sem começar uma música (SPEC-0018, seção 6).</summary>
public static class FairOrder
{
    /// <summary>Os pedidos que esperam, na ordem em que vão tocar.</summary>
    /// <param name="starts">
    /// Os começos desta noite que contam (o que toca, o tocado e o pulado), na ordem em que foram gravados: é ela que desempata
    /// dois no mesmo instante.
    /// </param>
    /// <param name="waiting">Os pedidos que esperam, na ordem em que foram gravados, que também desempata.</param>
    /// <param name="requestOf">A comanda e a hora de um pedido.</param>
    /// <typeparam name="T">O pedido.</typeparam>
    public static IReadOnlyList<T> Sort<T>(
        IReadOnlyList<ComandaMoment> starts, IReadOnlyList<T> waiting, Func<T, ComandaMoment> requestOf) => throw new NotImplementedException();
}
