using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>Uma parada no meio de uma operação, logo depois de a fila gravar. O cancelamento de quem pediu não a solta.</summary>
internal sealed class QueuePause
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Espera a operação chegar aqui.</summary>
    public Task ArrivedAsync() => _arrived.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);

    public void Open() => _open.TrySetResult();

    public Task PassAsync()
    {
        _arrived.TrySetResult();
        return _open.Task.WaitAsync(Timeout);
    }
}
