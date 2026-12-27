using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Queue.Contracts;

/// <summary>Um pedido na fila, ou uma música da playlist da casa que está tocando.</summary>
public sealed record QueueItem
{
    public required Guid RequestId { get; init; }

    public required MediaItem Media { get; init; }

    /// <summary>A comanda que pediu; null é a playlist da casa.</summary>
    public int? Comanda { get; init; }

    /// <summary>O aparelho que pediu; null na playlist da casa.</summary>
    public Guid? DeviceId { get; init; }

    public required DateTimeOffset RequestedAt { get; init; }

    /// <summary>Quando começou a tocar; null enquanto espera.</summary>
    public DateTimeOffset? StartedAt { get; init; }

    /// <summary>1 é a próxima; 0 é a que toca.</summary>
    public required int Position { get; init; }

    /// <summary>Soma das durações dos pedidos na frente, sem contar a que toca.</summary>
    public required TimeSpan WaitAhead { get; init; }

    /// <summary>Votos a favor menos votos contra; 0 na música da casa.</summary>
    public int Score { get; init; }
}
