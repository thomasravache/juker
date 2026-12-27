using Juker.Infrastructure.Jobs;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Jobs;

/// <summary>
/// Apaga o que veio de fora do catálogo e venceu, de todos os bares: quem buscou, quando a noite acaba; o resultado, com mais
/// de 7 dias; e os dados do vídeo, com mais de 30 sem consulta (ADR-0024).
/// </summary>
internal sealed class OldExternalsJob(CatalogDbContext db, IVenuesModule venues, TimeProvider time) : IDailyJob
{
    private static readonly TimeSpan VideoRetention = TimeSpan.FromDays(30);

    public string Name => "buscas e músicas de fora do catálogo";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await DeleteEndedNightsAsync(now, cancellationToken).ConfigureAwait(false);

        var oldestResult = now - SavedResult.Validity;
        await db.SavedResultsOfAllVenues
            .Where(result => result.SavedAt < oldestResult)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // O que não entra mais em conta nenhuma da cota.
        var oldestCall = now - SearchQuota.Memory;
        await db.SentSearchesOfAllVenues
            .Where(call => call.SentAt < oldestCall)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        // A linha fica: o veto do bar e a marca de falha na TV são do vídeo e valem se ele voltar por outra busca.
        var oldestVideo = now - VideoRetention;
        await db.Media
            .Where(media => media.IsExternal && media.ImportedAt < oldestVideo && media.Duration > TimeSpan.Zero)
            .ExecuteUpdateAsync(
                media => media
                    .SetProperty(old => old.Title, "")
                    .SetProperty(old => old.Artist, "")
                    .SetProperty(old => old.Duration, TimeSpan.Zero),
                cancellationToken)
            .ConfigureAwait(false);
    }

    // A noite vira na hora de cada bar.
    private async Task DeleteEndedNightsAsync(DateTimeOffset now, CancellationToken ct)
    {
        var withSearches = await db.ExternalSearchesOfAllVenues
            .Select(search => search.VenueId)
            .Distinct()
            .ToListAsync(ct)
            .ConfigureAwait(false);
        foreach (var venue in withSearches)
        {
            var tonight = (await venues.GetRulesAsync(venue, ct).ConfigureAwait(false)).NightOf(now);
            await db.ExternalSearchesOfAllVenues
                .Where(search => search.VenueId == venue && search.Night < tonight)
                .ExecuteDeleteAsync(ct)
                .ConfigureAwait(false);
        }
    }
}
