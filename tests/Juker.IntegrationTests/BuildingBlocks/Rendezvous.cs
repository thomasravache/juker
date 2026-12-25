namespace Juker.IntegrationTests.BuildingBlocks;

/// <summary>Ponto de encontro: quem chega espera até todos chegarem, ou falha no prazo.</summary>
internal sealed class Rendezvous(int participants)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly TaskCompletionSource _everyoneArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _missing = participants;

    public Task ArriveAsync(CancellationToken ct)
    {
        if (Interlocked.Decrement(ref _missing) == 0)
        {
            _everyoneArrived.TrySetResult();
        }

        return _everyoneArrived.Task.WaitAsync(Timeout, ct);
    }
}
