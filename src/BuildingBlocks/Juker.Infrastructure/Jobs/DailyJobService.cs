using Microsoft.Extensions.Hosting;

namespace Juker.Infrastructure.Jobs;

/// <summary>Roda as tarefas diárias 1 minuto depois da subida e, dali em diante, todo dia no <see cref="DailySchedule"/>.</summary>
internal sealed class DailyJobService(DailyJobRunner runner, TimeProvider timeProvider) : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstDelay, timeProvider, stoppingToken).ConfigureAwait(false);
            while (true)
            {
                await runner.RunAsync(stoppingToken).ConfigureAwait(false);
                await SleepUntilAsync(DailySchedule.Next(timeProvider.GetUtcNow()), stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // servidor desligando
        }
    }

    // Em volta porque o temporizador pode tocar um pouco antes da hora, e a rodada se repetiria às 05:15 em ponto.
    private async Task SleepUntilAsync(DateTimeOffset wakeUp, CancellationToken cancellationToken)
    {
        while (wakeUp - timeProvider.GetUtcNow() is { Ticks: > 0 } left)
        {
            await Task.Delay(left, timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }
}
