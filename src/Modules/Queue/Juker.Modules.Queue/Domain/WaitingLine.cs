using Juker.Modules.Queue.Contracts;

namespace Juker.Modules.Queue.Domain;

/// <summary>Os pedidos que esperam, na ordem em que vão tocar. É a única lista: a posição, a espera e o começo saem dela.</summary>
internal static class WaitingLine
{
    /// <param name="starts">Os começos desta noite que contam, na ordem em que foram gravados.</param>
    /// <param name="waiting">Os pedidos de comanda que esperam, na ordem em que foram gravados.</param>
    public static IReadOnlyList<ScoredRequest> Sort(IReadOnlyList<ComandaMoment> starts, IReadOnlyList<ScoredRequest> waiting) =>
        FairOrder.Sort(
            starts, waiting, item => new ComandaMoment(item.Request.Comanda!.Value, item.Request.RequestedAt), item => item.Score);

    /// <summary>A mesma ordem, com a posição e a espera de cada um.</summary>
    public static IReadOnlyList<QueueItem> ToItems(IReadOnlyList<ComandaMoment> starts, IReadOnlyList<ScoredRequest> waiting)
    {
        var items = new List<QueueItem>(waiting.Count);
        var ahead = TimeSpan.Zero;
        foreach (var (request, score) in Sort(starts, waiting))
        {
            items.Add(request.ToItem(items.Count + 1, ahead, score));
            ahead += request.Duration;
        }

        return items;
    }
}
