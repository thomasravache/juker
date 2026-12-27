using Juker.Infrastructure.Jobs;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Jobs;

/// <summary>
/// Apaga o que veio de fora do catálogo e venceu, de todos os bares: quem buscou ou colou um link, quando a noite acaba; o resultado, com mais
/// de 7 dias; e o vídeo, com mais de 30 sem consulta (ADR-0024).
/// </summary>
internal sealed class OldExternalsJob(CatalogDbContext db, IVenuesModule venues, TimeProvider time) : IDailyJob
{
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

        await DeleteOldVideosAsync(now - Media.ExternalValidity, cancellationToken).ConfigureAwait(false);
    }

    private async Task DeleteOldVideosAsync(DateTimeOffset oldest, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // Uma busca pode estar gravando o mesmo vídeo, e um bar, vetando: cada um na sua vez.
            await db.WaitForOtherImportsAsync(ct).ConfigureAwait(false);
            var old = db.Media.Where(media => media.IsExternal && media.ImportedAt < oldest);
            await old
                .Where(media => media.Available && !db.MediaBansOfAllVenues.Any(ban => ban.MediaId == media.Id))
                .ExecuteDeleteAsync(ct)
                .ConfigureAwait(false);

            // Destas a linha fica, sem os dados: o veto e a marca de falha na TV valem se o vídeo voltar por outra busca.
            await old
                .Where(media => media.Duration > TimeSpan.Zero)
                .ExecuteUpdateAsync(
                    media => media
                        .SetProperty(marked => marked.Title, "")
                        .SetProperty(marked => marked.Artist, "")
                        .SetProperty(marked => marked.Duration, TimeSpan.Zero),
                    ct)
                .ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
        }
    }

    // A noite vira na hora de cada bar.
    private async Task DeleteEndedNightsAsync(DateTimeOffset now, CancellationToken ct)
    {
        var used = await db.ExternalSearchesOfAllVenues
            .Select(search => search.VenueId)
            .Union(db.PastedLinksOfAllVenues.Select(link => link.VenueId))
            .ToListAsync(ct)
            .ConfigureAwait(false);
        foreach (var venue in used)
        {
            var tonight = (await venues.GetRulesAsync(venue, ct).ConfigureAwait(false)).NightOf(now);
            await db.ExternalSearchesOfAllVenues
                .Where(search => search.VenueId == venue && search.Night < tonight)
                .ExecuteDeleteAsync(ct)
                .ConfigureAwait(false);
            await db.PastedLinksOfAllVenues
                .Where(link => link.VenueId == venue && link.Night < tonight)
                .ExecuteDeleteAsync(ct)
                .ConfigureAwait(false);
        }
    }
}
