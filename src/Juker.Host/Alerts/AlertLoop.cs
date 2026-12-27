using Juker.Infrastructure.Telemetry;
using Microsoft.Extensions.Options;

namespace Juker.Host.Alerts;

/// <summary>Chama a leitura a cada 30 s, a primeira 30 s depois da subida. Sem endereço válido, não roda (SPEC-0008).</summary>
internal sealed class AlertLoop(
    IAlertMonitor monitor, AlertSender sender, IOptions<AlertOptions> options, TimeProvider time, ILogger<AlertLoop> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    private static readonly Action<ILogger, string, Exception?> LogInvalidAddress =
        LoggerMessage.Define<string>(LogLevel.Error, new EventId(1, nameof(LogInvalidAddress)), "{Motivo}");

    private static readonly Action<ILogger, Exception?> LogCheckFailed =
        LoggerMessage.Define(LogLevel.Error, new EventId(2, nameof(LogCheckFailed)), "A leitura dos avisos falhou");

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        if (sender.Address is { IsMissing: false, Error: { } error })
        {
            LogInvalidAddress(logger, error, null);
        }

        return options.Value.MonitorEnabled && sender.Address.Value is not null
            ? base.StartAsync(cancellationToken)
            : Task.CompletedTask;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                await CheckAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // servidor desligando
        }
    }

    private async Task CheckAsync(CancellationToken stoppingToken)
    {
        try
        {
            await monitor.CheckAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            // Uma exceção que escapasse daqui derrubaria o Juker inteiro.
            LogCheckFailed(logger, exception);
        }
    }
}
