namespace Juker.Modules.Queue.Contracts;

/// <summary>A fila do bar agora: a que toca, as próximas na ordem justa e se o bar aceita pedidos.</summary>
public sealed record QueueSnapshot(QueueItem? Now, IReadOnlyList<QueueItem> Next, bool AcceptingRequests);
