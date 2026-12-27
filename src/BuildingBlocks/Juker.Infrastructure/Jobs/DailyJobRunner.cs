using Juker.Infrastructure.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Juker.Infrastructure.Jobs;

/// <summary>Uma rodada das tarefas diárias: uma de cada vez, na ordem do registro, cada uma num escopo próprio.</summary>
public sealed class DailyJobRunner(
    IServiceProvider services, TimeProvider timeProvider, DailyJobAlerts alerts, ILogger<DailyJobRunner> logger)
{
    private static readonly Action<ILogger, string, double, Exception?> LogFinished =
        LoggerMessage.Define<string, double>(
            LogLevel.Information, new EventId(1, nameof(LogFinished)), "Tarefa diária {Job} terminada em {ElapsedMilliseconds:0} ms");

    private static readonly Action<ILogger, string, Exception?> LogFailed =
        LoggerMessage.Define<string>(LogLevel.Error, new EventId(2, nameof(LogFailed)), "Tarefa diária {Job} falhou");

    /// <summary>Roda todas as tarefas uma vez e devolve o <see cref="IDailyJob.Name"/> das que falharam.</summary>
    /// <exception cref="OperationCanceledException">A rodada foi cancelada; as tarefas que faltavam não rodaram.</exception>
    public async Task<IReadOnlyList<string>> RunAsync(CancellationToken cancellationToken)
    {
        List<string> failed = [];
        foreach (var descriptor in services.GetServices<DailyJobDescriptor>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            // O nome da classe só aparece se a tarefa nem chega a ser criada.
            var name = descriptor.JobType.Name;
            var started = timeProvider.GetTimestamp();
            try
            {
                var scope = services.CreateAsyncScope();
                await using (scope.ConfigureAwait(false))
                {
                    var job = (IDailyJob)scope.ServiceProvider.GetRequiredService(descriptor.JobType);
                    name = job.Name;
                    await job.RunAsync(cancellationToken).ConfigureAwait(false);
                }

                LogFinished(logger, name, timeProvider.GetElapsedTime(started).TotalMilliseconds, null);
                alerts.Report(descriptor.JobType, name, failed: false);
            }
            catch (Exception exception) when (cancellationToken.IsCancellationRequested)
            {
                // Servidor desligando: o que a tarefa interrompida lançar, seja o que for, não é falha dela.
                throw new OperationCanceledException("A rodada foi cancelada.", exception, cancellationToken);
            }
            catch (Exception exception)
            {
                LogFailed(logger, name, exception);
                alerts.Report(descriptor.JobType, name, failed: true);
                failed.Add(name);
            }
        }

        return failed;
    }
}
