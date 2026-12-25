using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Time.Testing;

namespace Juker.IntegrationTests.Cli;

/// <summary>
/// Relógio falso que avisa cada temporizador criado, com a hora em que ele toca. O teste só adianta o relógio depois de
/// saber que o serviço dorme até a hora esperada; antes disso, a rodada seguinte se perderia.
/// </summary>
internal sealed class SleepClock(DateTimeOffset start) : FakeTimeProvider(start)
{
    // Só contra impasse: a espera termina quando o temporizador nasce.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly Channel<DateTimeOffset> _sleeps = Channel.CreateUnbounded<DateTimeOffset>();
    private readonly ConcurrentQueue<DateTimeOffset> _wakeUps = new();

    /// <summary>A hora em que toca cada temporizador criado até agora.</summary>
    public IReadOnlyList<DateTimeOffset> WakeUps => [.. _wakeUps];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var wakeUp = GetUtcNow() + dueTime;
        var timer = base.CreateTimer(callback, state, dueTime, period);
        _wakeUps.Enqueue(wakeUp);
        _sleeps.Writer.TryWrite(wakeUp);
        return timer;
    }

    /// <summary>Espera alguém dormir até <paramref name="wakeUp"/>.</summary>
    public async Task AsleepUntilAsync(DateTimeOffset wakeUp, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Timeout);
        try
        {
            while (await _sleeps.Reader.ReadAsync(deadline.Token) != wakeUp)
            {
                // outro temporizador do host
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Ninguém dormiu até {wakeUp:O}. Temporizadores criados: [{string.Join(", ", WakeUps.Select(at => $"{at:O}"))}].", exception);
        }
    }
}
