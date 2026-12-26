using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Playback.Infrastructure;

/// <summary>Faz na fila e no catálogo o que a regra decidiu, com uma linha de log para cada acontecimento.</summary>
internal sealed class SongChanges(IQueueModule queue, ICatalogModule catalog, ILogger<SongChanges> logger)
{
    private static readonly Action<ILogger, Guid, Guid, Exception?> LogStarted = LoggerMessage.Define<Guid, Guid>(
        LogLevel.Information, new EventId(1, nameof(LogStarted)), "Música começou no bar {Bar}: pedido {Pedido}");

    private static readonly Action<ILogger, Guid, Guid, FinishReason, Exception?> LogFinished = LoggerMessage.Define<Guid, Guid, FinishReason>(
        LogLevel.Information, new EventId(2, nameof(LogFinished)), "Música acabou no bar {Bar}: pedido {Pedido}, motivo {Motivo}");

    private static readonly Action<ILogger, Guid, Guid, Exception?> LogEndIgnored = LoggerMessage.Define<Guid, Guid>(
        LogLevel.Information, new EventId(3, nameof(LogEndIgnored)), "Fim ignorado no bar {Bar}, cedo demais: pedido {Pedido}");

    private static readonly Action<ILogger, Guid, Guid, Exception?> LogBraked = LoggerMessage.Define<Guid, Guid>(
        LogLevel.Warning, new EventId(4, nameof(LogBraked)), "Freio ligou no bar {Bar}, com falhas seguidas até o pedido {Pedido}");

    private static readonly Action<ILogger, Guid, Guid, Exception?> LogReleased = LoggerMessage.Define<Guid, Guid>(
        LogLevel.Information, new EventId(5, nameof(LogReleased)), "Freio soltou no bar {Bar}: o pedido {Pedido} tocou");

    private static readonly Action<ILogger, Guid, Guid, Guid, Exception?> LogUnplayable = LoggerMessage.Define<Guid, Guid, Guid>(
        LogLevel.Warning,
        new EventId(6, nameof(LogUnplayable)),
        "Vídeo saiu do catálogo no bar {Bar}: música {Musica}, recusada antes de o pedido {Pedido} tocar");

    /// <param name="venue">O bar.</param>
    /// <param name="playing">A música atual, antes da decisão.</param>
    /// <param name="before">O estado antes da decisão.</param>
    /// <param name="decision">O que fazer.</param>
    /// <param name="ct">Cancela as chamadas.</param>
    /// <returns>Se a fila mudou.</returns>
    public async Task<bool> ApplyAsync(
        VenueId venue, QueueItem? playing, PlayerState before, PlayerDecision decision, CancellationToken ct)
    {
        if (playing is not null)
        {
            await ChangeCurrentAsync(venue, playing, before, decision, ct).ConfigureAwait(false);
        }

        if (!decision.StartNext || await queue.StartAsync(venue, decision.HouseFirst, ct).ConfigureAwait(false) is not { } started)
        {
            return decision.Finish is not null;
        }

        LogStarted(logger, venue.Value, started.RequestId, null);
        return true;
    }

    private async Task ChangeCurrentAsync(
        VenueId venue, QueueItem playing, PlayerState before, PlayerDecision decision, CancellationToken ct)
    {
        if (decision.EndIgnored)
        {
            LogEndIgnored(logger, venue.Value, playing.RequestId, null);
        }

        if (decision.Finish is { } reason && await queue.FinishAsync(venue, playing.RequestId, reason, ct).ConfigureAwait(false))
        {
            LogFinished(logger, venue.Value, playing.RequestId, reason, null);
        }

        foreach (var mediaId in decision.Unplayable)
        {
            await catalog.MarkUnplayableAsync(mediaId, ct).ConfigureAwait(false);
            LogUnplayable(logger, venue.Value, mediaId, playing.RequestId, null);
        }

        if (before.IsBraked != decision.State.IsBraked)
        {
            (decision.State.IsBraked ? LogBraked : LogReleased)(logger, venue.Value, playing.RequestId, null);
        }
    }
}
