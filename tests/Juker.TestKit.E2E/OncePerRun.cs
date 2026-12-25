#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0031): lança NotImplementedException até a implementação
namespace Juker.TestKit.E2E;

/// <summary>
/// Um recurso caro da execução inteira (o AppHost): sobe no primeiro uso, serve todas as classes e é desligado uma
/// vez, no fim da execução (SPEC-0031, seção 6).
/// </summary>
internal sealed class OncePerRun<T> : IAsyncDisposable
    where T : class, IAsyncDisposable
{
    private readonly Func<CancellationToken, Task<T>> _start;

    public OncePerRun(Func<CancellationToken, Task<T>> start)
    {
        _start = start;
    }

    public Task<T> GetAsync(CancellationToken cancellationToken) => throw new NotImplementedException();

    public ValueTask DisposeAsync() => throw new NotImplementedException();
}
