using Juker.Infrastructure;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Infrastructure;

/// <summary>
/// As vagas e os resultados das buscas fora do catálogo. Cada passo é uma transação curta, e nenhuma fica aberta enquanto o
/// fornecedor responde.
/// </summary>
internal sealed class SearchLedger(CatalogDbContext db, ExternalResultsReader reader, IIdGenerator ids, TimeProvider time)
{
    /// <summary>
    /// Acha o resultado guardado ou reserva, de uma vez, a vaga da comanda, a da hora e a do dia. Uma por vez no servidor
    /// inteiro: o que esta lê já tem as vagas de quem veio antes.
    /// </summary>
    /// <param name="key">A mesma de <see cref="SavedResult.Key"/>.</param>
    public async Task<SearchSlot> ReserveAsync(
        GuestIdentity guest, string text, string key, bool karaoke, int limit, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForOtherSearchesAsync(ct).ConfigureAwait(false);

            // O relógio só é lido com a vez: assim a hora segue a ordem em que as vagas são gravadas.
            var now = time.GetUtcNow();
            var oldest = now - SavedResult.Validity;
            var saved = await db.SavedResultsOfAllVenues
                .AsNoTracking()
                .SingleOrDefaultAsync(result => result.Key == key && result.SavedAt >= oldest, ct)
                .ConfigureAwait(false);

            SearchSlot slot;
            if (saved is not null)
            {
                slot = new SearchSlot(SearchVerdict.Allowed, await FindOrAddAsync(guest, text, key, karaoke, now, ct).ConfigureAwait(false));
                slot.Search!.Answer(saved.MediaIds);
            }
            else
            {
                var used = await reader.CountUsedAsync(guest, ct).ConfigureAwait(false);
                var (sent, endedAt) = await ReadSentAsync(now, ct).ConfigureAwait(false);
                var verdict = SearchQuota.Check(used, limit, sent, endedAt, now);
                if (verdict != SearchVerdict.Allowed)
                {
                    return new SearchSlot(verdict);
                }

                var search = new ExternalSearch(ids.NewId(), guest, text, key, karaoke, isSpent: true, now);
                db.ExternalSearches.Add(search);
                slot = new SearchSlot(verdict, search, AddSent(guest.Venue, now));
            }

            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return slot;
        }
    }

    /// <summary>A vaga da nova tentativa, que gasta da hora e do dia, mas não da comanda. Nula se não há.</summary>
    public async Task<SentSearch?> ReserveRetryAsync(VenueId venue, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForOtherSearchesAsync(ct).ConfigureAwait(false);
            var now = time.GetUtcNow();
            var (sent, endedAt) = await ReadSentAsync(now, ct).ConfigureAwait(false);
            if (!SearchQuota.CanSend(sent, endedAt, now))
            {
                return null;
            }

            var retry = AddSent(venue, now);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return retry;
        }
    }

    /// <summary>O fornecedor respondeu a esta chamada que a cota acabou: nada mais sai até o dia dela virar.</summary>
    public Task CloseDayAsync(SentSearch sent, CancellationToken ct) => db.SentSearches
        .Where(call => call.Id == sent.Id)
        .ExecuteUpdateAsync(call => call.SetProperty(refused => refused.QuotaEnded, true), ct);

    /// <summary>Guarda os vídeos e o resultado, e responde a busca.</summary>
    public async Task AnswerAsync(ExternalSearch search, IReadOnlyList<ListedVideo> videos, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // A mesma vez da importação: duas buscas, ou uma busca e uma planilha, podem trazer o mesmo vídeo novo.
            await db.WaitForOtherImportsAsync(ct).ConfigureAwait(false);
            var now = time.GetUtcNow();
            var mediaIds = await SaveVideosAsync(videos, now, ct).ConfigureAwait(false);

            var saved = await db.SavedResultsOfAllVenues.SingleOrDefaultAsync(result => result.Key == search.Key, ct).ConfigureAwait(false);
            if (saved is null)
            {
                saved = new SavedResult(search.Key, search.VenueId);
                db.SavedResults.Add(saved);
            }

            saved.Renew(search.VenueId, mediaIds, now);
            search.Answer(mediaIds);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
        }
    }

    /// <summary>A busca falhou: a vaga da comanda volta. As da hora e do dia não, porque a chamada saiu.</summary>
    public Task ReleaseAsync(ExternalSearch search, CancellationToken ct) =>
        db.ExternalSearches.Where(made => made.Id == search.Id).ExecuteDeleteAsync(ct);

    // Repetir o texto na mesma noite é a mesma busca. Com resultado guardado, a primeira vez da comanda também não gasta.
    private async Task<ExternalSearch> FindOrAddAsync(
        GuestIdentity guest, string text, string key, bool karaoke, DateTimeOffset now, CancellationToken ct)
    {
        var made = await db.ExternalSearches
            .Of(guest)
            .Where(search => search.Key == key && search.MediaIds != null)
            .OrderBy(search => search.RequestedAt)
            .ThenBy(search => search.Id)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
        if (made is null)
        {
            made = new ExternalSearch(ids.NewId(), guest, text, key, karaoke, isSpent: false, now);
            db.ExternalSearches.Add(made);
        }

        return made;
    }

    private async Task<(IReadOnlyCollection<DateTimeOffset> Sent, DateTimeOffset? EndedAt)> ReadSentAsync(DateTimeOffset now, CancellationToken ct)
    {
        var oldest = now - SearchQuota.Memory;
        var calls = await db.SentSearchesOfAllVenues
            .Where(call => call.SentAt >= oldest)
            .Select(call => new { call.SentAt, call.QuotaEnded })
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return ([.. calls.Select(call => call.SentAt)], calls.Where(call => call.QuotaEnded).Max(call => (DateTimeOffset?)call.SentAt));
    }

    private SentSearch AddSent(VenueId venue, DateTimeOffset now)
    {
        var sent = new SentSearch(ids.NewId(), venue, now);
        db.SentSearches.Add(sent);
        return sent;
    }

    private async Task<Guid[]> SaveVideosAsync(IReadOnlyList<ListedVideo> videos, DateTimeOffset now, CancellationToken ct)
    {
        var codes = videos.Select(video => video.Id).ToList();
        var known = await db.Media
            .Where(media => codes.Contains(media.ExternalId))
            .ToDictionaryAsync(media => media.ExternalId, StringComparer.Ordinal, ct)
            .ConfigureAwait(false);
        var mediaIds = new List<Guid>(videos.Count);
        foreach (var video in videos)
        {
            if (!known.TryGetValue(video.Id, out var media))
            {
                media = Media.FromSearch(ids.NewId(), video.Id);
                db.Media.Add(media);
            }

            media.Refresh(video.Title, video.Channel, video.Duration!.Value, now);
            mediaIds.Add(media.Id);
        }

        return [.. mediaIds];
    }
}
