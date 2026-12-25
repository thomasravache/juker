using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features;

/// <summary>Por que um pedido não sai da fila, para o cliente e para o gerente.</summary>
internal static class RemovalErrors
{
    public static readonly Error RequestNotFound = new("REQUEST_NOT_FOUND", "Esse pedido não existe.", ErrorType.NotFound);

    public static readonly Error NotWaiting = new("NOT_WAITING", "Essa música não está mais esperando.", ErrorType.Conflict);
}
