using Juker.Modules.Queue.Contracts;

namespace Juker.Modules.Queue.Domain;

/// <summary>Os pedidos que esperam, na ordem justa.</summary>
internal static class WaitingLine
{
    /// <param name="starts">Os começos desta noite que contam, na ordem em que foram gravados.</param>
    /// <param name="waiting">Os pedidos de comanda que esperam, na ordem em que foram gravados.</param>
    public static IReadOnlyList<SongRequest> Sort(IReadOnlyList<ComandaMoment> starts, IReadOnlyList<SongRequest> waiting) =>
        FairOrder.Sort(starts, waiting, request => new ComandaMoment(request.Comanda!.Value, request.RequestedAt), _ => 0);

    /// <summary>A mesma ordem, com a posição e a espera de cada um.</summary>
    public static IReadOnlyList<QueueItem> ToItems(IReadOnlyList<ComandaMoment> starts, IReadOnlyList<SongRequest> waiting)
    {
        var items = new List<QueueItem>(waiting.Count);
        var ahead = TimeSpan.Zero;
        foreach (var request in Sort(starts, waiting))
        {
            items.Add(request.ToItem(items.Count + 1, ahead));
            ahead += request.Duration;
        }

        return items;
    }
}
