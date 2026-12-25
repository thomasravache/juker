using Juker.Infrastructure.Jobs;
using Juker.Modules.Sessions.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Sessions.Jobs;

/// <summary>Apaga as entradas feitas há mais de 30 dias, de todos os bares.</summary>
internal sealed class OldEntriesJob(SessionsDbContext db, TimeProvider time) : IDailyJob
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    public string Name => "entradas antigas dos clientes";

    public Task RunAsync(CancellationToken cancellationToken)
    {
        var oldest = time.GetUtcNow() - Retention;
        return db.EntriesOfAllVenues.Where(entry => entry.EnteredAt < oldest).ExecuteDeleteAsync(cancellationToken);
    }
}
