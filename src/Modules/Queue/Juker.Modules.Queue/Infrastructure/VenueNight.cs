using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Infrastructure;

/// <summary>A noite do bar pelo relógio, e a vez de escrever nela.</summary>
internal sealed class VenueNight(QueueDbContext db, IVenuesModule venues, TimeProvider time)
{
    /// <summary>O instante de agora, para quem só lê: leitura não espera a vez de ninguém.</summary>
    public async Task<NightMoment> NowAsync(VenueId venue, CancellationToken ct) =>
        At(await venues.GetRulesAsync(venue, ct).ConfigureAwait(false));

    /// <summary>
    /// Uma escrita por bar de cada vez: espera a vez, lê o relógio, faz a escrita e grava tudo ou nada. O que a escrita lê do
    /// banco já é o resultado de quem veio antes.
    /// </summary>
    public async Task<T> InTurnAsync<T>(VenueId venue, Func<NightMoment, Task<T>> write, CancellationToken ct)
    {
        var rules = await venues.GetRulesAsync(venue, ct).ConfigureAwait(false);
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForTurnAsync(venue, ct).ConfigureAwait(false);

            // O que uma operação anterior deste escopo carregou pode ter mudado: sem limpar, o EF devolveria a versão velha.
            db.ChangeTracker.Clear();

            // O relógio só é lido com a vez: assim a hora segue a ordem em que as escritas são gravadas.
            var result = await write(At(rules)).ConfigureAwait(false);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return result;
        }
    }

    // O Postgres guarda microssegundos: sem o corte, a hora devolvida agora seria diferente da lida depois.
    private NightMoment At(VenueRules rules)
    {
        var now = time.GetUtcNow();
        return new NightMoment(rules, now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)));
    }
}
