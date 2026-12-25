using Juker.Infrastructure.Jobs;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Queue.Jobs;

/// <summary>Apaga os pedidos, também os da casa, e os bloqueios criados há mais de 30 dias, de todos os bares.</summary>
internal sealed class OldRequestsJob(QueueDbContext db, TimeProvider time, ILogger<OldRequestsJob> logger) : IDailyJob
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private static readonly Action<ILogger, int, int, Exception?> LogDeleted = LoggerMessage.Define<int, int>(
        LogLevel.Information,
        new EventId(1, nameof(LogDeleted)),
        "Limpeza da fila: {Requests} pedido(s) e {Blocks} bloqueio(s) com mais de trinta dias apagados");

    public string Name => "pedidos e bloqueios antigos";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var oldest = time.GetUtcNow() - Retention;
        var requests = await db.RequestsOfAllVenues
            .Where(request => request.RequestedAt < oldest)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        var blocks = await db.BlocksOfAllVenues
            .Where(block => block.CreatedAt < oldest)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        LogDeleted(logger, requests, blocks, null);
    }
}
