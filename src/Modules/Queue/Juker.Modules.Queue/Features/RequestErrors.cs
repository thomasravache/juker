using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features;

/// <summary>Por que não dá para mexer num pedido: tirar da fila, para o cliente e para o gerente, e votar nele.</summary>
internal static class RequestErrors
{
    public static readonly Error RequestNotFound = new("REQUEST_NOT_FOUND", "Esse pedido não existe.", ErrorType.NotFound);

    public static readonly Error NotWaiting = new("NOT_WAITING", "Essa música não está mais esperando.", ErrorType.Conflict);
}
