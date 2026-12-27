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
    /// <param name="scoreOf">Os votos a favor menos os votos contra de um pedido.</param>
    /// <typeparam name="T">O pedido.</typeparam>
    public static IReadOnlyList<T> Sort<T>(
        IReadOnlyList<ComandaMoment> starts, IReadOnlyList<T> waiting, Func<T, ComandaMoment> requestOf, Func<T, int> scoreOf)
    {
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(waiting);
        ArgumentNullException.ThrowIfNull(requestOf);

        // Esqueleto do contrato (SPEC-0019): a ordem ainda não olha o saldo.
        ArgumentNullException.ThrowIfNull(scoreOf);

        // O número do último começo de cada comanda. O OrderBy não troca a ordem de quem empata.
        var lastStart = new Dictionary<int, int>();
        var started = 0;
        foreach (var start in starts.OrderBy(start => start.At))
        {
            lastStart[start.Comanda] = ++started;
        }

        // Cada comanda entra uma vez, com os pedidos dela. Só empatam as que não começaram nenhuma, e aí vale o primeiro pedido.
        var turns = new PriorityQueue<Queue<T>, (int LastStart, int FirstRequest)>();
        var requests = waiting
            .Select(request => (Request: request, Moment: requestOf(request)))
            .OrderBy(request => request.Moment.At)
            .Select((request, index) => (request.Request, request.Moment.Comanda, Index: index));
        foreach (var comanda in requests.GroupBy(request => request.Comanda))
        {
            turns.Enqueue(
                new Queue<T>(comanda.Select(request => request.Request)),
                (lastStart.GetValueOrDefault(comanda.Key), comanda.First().Index));
        }

        // A comanda que toca volta para o fim da roda, como se a música dela já tivesse começado.
        var order = new List<T>(waiting.Count);
        while (turns.TryDequeue(out var ofComanda, out _))
        {
            order.Add(ofComanda.Dequeue());
            if (ofComanda.Count > 0)
            {
                turns.Enqueue(ofComanda, (++started, 0));
            }
        }

        return order;
    }
}
