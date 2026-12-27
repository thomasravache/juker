using Juker.Infrastructure;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Sessions.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Infrastructure;

/// <summary>
/// As vagas dos links colados, à parte das buscas. Como no <see cref="SearchLedger"/>, cada passo é uma transação curta, e
/// nenhuma fica aberta enquanto o fornecedor responde.
/// </summary>
internal sealed class LinkLedger(CatalogDbContext db, ExternalVideos videos, IIdGenerator ids, TimeProvider time)
{
    /// <summary>Grava a vaga da comanda e devolve o ID dela, ou nulo se os links da noite acabaram.</summary>
    public async Task<Guid?> ReserveAsync(GuestIdentity guest, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // A mesma vez das buscas: a conta e a vaga são uma operação só, em qualquer processo.
            await db.WaitForOtherSearchesAsync(ct).ConfigureAwait(false);
            var now = time.GetUtcNow();
            var onAirSince = now - ExternalResultsReader.OnAirLimit;
            var used = await db.PastedLinks
                .CountAsync(
                    link => link.Night == guest.Night
                        && link.Comanda == guest.Comanda
                        && (link.IsAnswered || link.PastedAt > onAirSince),
                    ct)
                .ConfigureAwait(false);
            if (used >= PastedLink.MaxPerNight)
            {
                return null;
            }

            var pasted = new PastedLink(ids.NewId(), guest, now);
            db.PastedLinks.Add(pasted);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return pasted.Id;
        }
    }

    /// <summary>O fornecedor respondeu: o link está gasto, e o vídeo que pode tocar fica no catálogo.</summary>
    /// <param name="video">Nulo se não há vídeo, ou se ele não pode tocar.</param>
    public async Task AnswerAsync(Guid pastedId, ListedVideo? video, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            if (video is not null)
            {
                await db.WaitForOtherImportsAsync(ct).ConfigureAwait(false);
                await videos.PutAsync([video], time.GetUtcNow(), ct).ConfigureAwait(false);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            // Num comando, e não pela entidade: a limpeza da noite que acabou pode ter apagado a vaga, e isso não é erro.
            await db.PastedLinks
                .Where(link => link.Id == pastedId)
                .ExecuteUpdateAsync(link => link.SetProperty(answered => answered.IsAnswered, true), ct)
                .ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
        }
    }

    /// <summary>A consulta falhou: a vaga da comanda volta.</summary>
    public Task ReleaseAsync(Guid pastedId, CancellationToken ct) =>
        db.PastedLinks.Where(link => link.Id == pastedId).ExecuteDeleteAsync(ct);
}
