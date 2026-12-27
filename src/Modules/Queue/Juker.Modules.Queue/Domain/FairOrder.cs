namespace Juker.Modules.Queue.Domain;

/// <summary>
/// A ordem da fila: uma música de cada comanda por volta e, entre as que ainda não tocaram nela, primeiro a de maior saldo de
/// votos. No empate, a que está há mais tempo sem começar uma música (SPEC-0018 e SPEC-0019, seção 6).
/// </summary>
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
        ArgumentNullException.ThrowIfNull(scoreOf);

        var night = new Rounds();
        foreach (var start in starts.OrderBy(start => start.At))
        {
            night.Start(start.Comanda);
        }

        // Cada comanda com os pedidos dela, na ordem do primeiro. O OrderBy não troca a ordem de quem empata.
        var lines = waiting
            .Select(request => (Request: request, Moment: requestOf(request)))
            .OrderBy(request => request.Moment.At)
            .GroupBy(request => request.Moment.Comanda, request => request.Request)
            .Select(comanda => (Comanda: comanda.Key, Requests: new Queue<T>(comanda)))
            .ToList();

        // Cada posição é escolhida como se a música da anterior já tivesse começado.
        var order = new List<T>(waiting.Count);
        while (lines.Count > 0)
        {
            var candidates = lines.Where(line => !night.HasPlayed(line.Comanda)).ToList();
            if (candidates.Count == 0)
            {
                // A volta acabou: são candidatas todas, menos a que começou a última música, se há outra esperando.
                candidates = lines.Count > 1 ? [.. lines.Where(line => line.Comanda != night.Last)] : lines;
            }

            // No empate fica a de cima na lista, que é a do pedido mais antigo.
            var next = candidates
                .OrderByDescending(line => scoreOf(line.Requests.Peek()))
                .ThenBy(line => night.LastStartOf(line.Comanda))
                .First();
            order.Add(next.Requests.Dequeue());
            night.Start(next.Comanda);
            if (next.Requests.Count == 0)
            {
                lines.Remove(next);
            }
        }

        return order;
    }

    /// <summary>Os começos da noite e a volta atual: o trecho em que nenhuma comanda repete.</summary>
    private sealed class Rounds
    {
        private readonly HashSet<int> _current = [];
        private readonly Dictionary<int, int> _lastStart = [];
        private int _started;

        /// <summary>A comanda do último começo; nula se ninguém começou.</summary>
        public int? Last { get; private set; }

        public bool HasPlayed(int comanda) => _current.Contains(comanda);

        /// <summary>O número do último começo da comanda; 0 se ela não começou nenhuma.</summary>
        public int LastStartOf(int comanda) => _lastStart.GetValueOrDefault(comanda);

        public void Start(int comanda)
        {
            // Quem repete abre uma volta nova, só com ela.
            if (!_current.Add(comanda))
            {
                _current.Clear();
                _current.Add(comanda);
            }

            _lastStart[comanda] = ++_started;
            Last = comanda;
        }
    }
}
