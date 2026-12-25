using Juker.Infrastructure.Jobs;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Jobs;

/// <summary>Apaga as sessões vencidas do painel, de todos os bares.</summary>
internal sealed class ExpiredSessionsJob(VenuesDbContext db, TimeProvider time) : IDailyJob
{
    public string Name => "sessões vencidas da equipe";

    public Task RunAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return db.SessionsOfAllVenues.Where(session => session.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
    }
}
