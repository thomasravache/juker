using Juker.Infrastructure;

namespace Juker.IntegrationTests.Queue;

/// <summary>Códigos cada vez menores: quem desempata pelo <c>RequestId</c> inverte a ordem dos pedidos. Não se repetem entre hosts.</summary>
internal sealed class DescendingIds : IIdGenerator
{
    private static int _next = int.MaxValue;

    public Guid NewId() => new(Interlocked.Decrement(ref _next), 0, 0x7000, [0x80, 0, 0, 0, 0, 0, 0, 0]);
}
