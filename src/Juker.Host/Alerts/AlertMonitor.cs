using Juker.Infrastructure.Telemetry;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Host.Alerts;

/// <summary>Lê a situação dos bares e do servidor e manda os avisos (SPEC-0008).</summary>
internal sealed class AlertMonitor(
    IServiceScopeFactory scopes,
    AlertSender sender,
    ServerErrorAlerts errors,
    DailyJobAlerts jobs,
    TimeProvider time,
    ILogger<AlertMonitor> logger) : IAlertMonitor, IDisposable
{
    private static readonly Action<ILogger, string, Exception?> LogAlert =
        LoggerMessage.Define<string>(LogLevel.Warning, new EventId(1, nameof(LogAlert)), "Aviso: {Aviso}");

    private static readonly Action<ILogger, string, Exception?> LogNotDelivered =
        LoggerMessage.Define<string>(LogLevel.Warning, new EventId(2, nameof(LogNotDelivered)), "Aviso não entregue: {Motivo}");

    private static readonly Action<ILogger, Exception?> LogListFailed =
        LoggerMessage.Define(LogLevel.Error, new EventId(3, nameof(LogListFailed)), "Não deu para ler os bares com TV conectada");

    private static readonly Action<ILogger, Guid, Exception?> LogVenueFailed =
        LoggerMessage.Define<Guid>(LogLevel.Error, new EventId(4, nameof(LogVenueFailed)), "Não deu para ler a situação do bar {Bar}");

    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly VenueAlerts _venues = new();

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Lê tudo antes de mandar: um destino lento não muda o que a leitura encontrou.
            string[] texts =
            [
                .. await ReadVenuesAsync(cancellationToken).ConfigureAwait(false),
                .. errors.Read(time.GetUtcNow()),
                .. jobs.Read(),
            ];
            foreach (var text in texts)
            {
                await DeliverAsync(text, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _turn.Release();
        }
    }

    public void Dispose() => _turn.Dispose();

    private static VenueTrouble? TroubleOf(PlayerProblem? problem) => problem switch
    {
        null => null,
        PlayerProblem.VideosFailing => VenueTrouble.VideosFailing,
        _ => VenueTrouble.NoSound,
    };

    private async Task DeliverAsync(string text, CancellationToken cancellationToken)
    {
        LogAlert(logger, text, null);
        if (sender.Address.Value is not null
            && await sender.SendAsync(text, cancellationToken).ConfigureAwait(false) is { } reason)
        {
            LogNotDelivered(logger, reason, null);
        }
    }

    private async Task<IReadOnlyList<string>> ReadVenuesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<VenueId> connected;
        try
        {
            connected = await ListAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogListFailed(logger, exception);
            return [];
        }

        _venues.Keep(connected);
        List<VenueReading> readings = [];
        foreach (var venue in connected)
        {
            try
            {
                readings.Add(await ReadAsync(venue, cancellationToken).ConfigureAwait(false));
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                LogVenueFailed(logger, venue.Value, exception);
            }
        }

        return [.. readings.OrderBy(reading => reading.Name, StringComparer.InvariantCultureIgnoreCase).SelectMany(_venues.Read)];
    }

    private async Task<IReadOnlyList<VenueId>> ListAsync(CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            return await scope.ServiceProvider.GetRequiredService<IConnectedVenues>().ListAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // Um escopo para cada bar: o escopo é preso ao primeiro bar que usa (ADR-0022).
    private async Task<VenueReading> ReadAsync(VenueId venue, CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var venues = scope.ServiceProvider.GetRequiredService<IVenuesModule>();
            var info = await venues.FindAsync(venue, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"O bar {venue.Value} não existe.");
            var rules = await venues.GetRulesAsync(venue, cancellationToken).ConfigureAwait(false);
            var status = await scope.ServiceProvider.GetRequiredService<IPlaybackModule>()
                .GetStatusAsync(venue, cancellationToken).ConfigureAwait(false);
            var queue = await scope.ServiceProvider.GetRequiredService<IQueueModule>()
                .GetAsync(venue, cancellationToken).ConfigureAwait(false);
            var now = time.GetUtcNow();
            return new VenueReading
            {
                Venue = venue,
                Name = info.Name,
                At = now,
                Night = rules.NightOf(now),
                Online = status.Online,
                LastSeenAt = status.LastSeenAt,
                Paused = status.Paused,
                AcceptingRequests = queue.AcceptingRequests,
                SongNight = queue.Now?.StartedAt is { } startedAt ? rules.NightOf(startedAt) : null,
                Trouble = TroubleOf(status.Problem),
            };
        }
    }
}
