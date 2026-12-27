using Juker.Infrastructure.Jobs;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Catalog.Jobs;

/// <summary>Apaga os textos procurados e não achados nas noites de mais de 30 dias atrás, de todos os bares.</summary>
internal sealed class OldMissedSearchesJob(
    CatalogDbContext db, IVenuesModule venues, TimeProvider time, ILogger<OldMissedSearchesJob> logger) : IDailyJob
{
    private const int RetentionDays = 30;

    private static readonly Action<ILogger, int, Exception?> LogDeleted = LoggerMessage.Define<int>(
        LogLevel.Information,
        new EventId(1, nameof(LogDeleted)),
        "Limpeza das buscas sem resultado: {Texts} texto(s) de mais de trinta dias atrás apagados");

    public string Name => "buscas sem resultado antigas";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var withMisses = await db.MissedSearchesOfAllVenues
            .Select(missed => missed.VenueId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var deleted = 0;
        foreach (var venue in withMisses)
        {
            // A noite vira na hora de cada bar.
            var oldest = (await venues.GetRulesAsync(venue, cancellationToken).ConfigureAwait(false)).NightOf(now).AddDays(-RetentionDays);
            deleted += await db.MissedSearchesOfAllVenues
                .Where(missed => missed.VenueId == venue && missed.Night < oldest)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        LogDeleted(logger, deleted, null);
    }
}
