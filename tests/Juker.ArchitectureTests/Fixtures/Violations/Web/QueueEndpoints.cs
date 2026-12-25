using Juker.Modules.Queue.Contracts;

namespace Juker.Web.Components;

/// <summary>Controle negativo do ARQ-09: a rota, que não é componente, chama a interface do .Contracts.</summary>
public static class QueueEndpoints
{
    public static Task<QueueSnapshot> ReadAsync(IQueueReader queue, Guid venueId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(queue);
        return queue.ReadAsync(venueId, cancellationToken);
    }
}
