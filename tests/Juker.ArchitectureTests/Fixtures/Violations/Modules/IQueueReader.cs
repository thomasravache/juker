namespace Juker.Modules.Queue.Contracts;

/// <summary>Interface pública do módulo Queue: quem a chama é a rota, não o componente (ARQ-09).</summary>
public interface IQueueReader
{
    Task<QueueSnapshot> ReadAsync(Guid venueId, CancellationToken cancellationToken);
}
