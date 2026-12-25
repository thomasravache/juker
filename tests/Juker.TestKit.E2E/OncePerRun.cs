namespace Juker.TestKit.E2E;

/// <summary>
/// Um recurso caro da execução inteira (o AppHost): sobe no primeiro uso, serve todas as classes e é desligado uma
/// vez, no fim da execução (SPEC-0031, seção 6).
/// </summary>
internal sealed class OncePerRun<T> : IAsyncDisposable
    where T : class, IAsyncDisposable
{
    private readonly Func<CancellationToken, Task<T>> _start;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private T? _current;

    public OncePerRun(Func<CancellationToken, Task<T>> start)
    {
        _start = start;
    }

    /// <summary>O recurso da execução; se a subida falhar, o próximo pedido tenta de novo.</summary>
    public async Task<T> GetAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return _current ??= await _start(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _gate.Dispose();
        if (_current is not null)
        {
            await _current.DisposeAsync();
            _current = null;
        }
    }
}
