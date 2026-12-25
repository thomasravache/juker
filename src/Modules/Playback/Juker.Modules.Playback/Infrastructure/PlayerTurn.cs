using Juker.Modules.Playback.Domain;
using Juker.Modules.Playback.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Playback.Infrastructure;

/// <summary>A TV do bar pelo relógio, e a vez de mexer nela.</summary>
internal sealed class PlayerTurn(PlaybackDbContext db, IVenuesModule venues, TimeProvider time)
{
    /// <summary>O instante de agora, para quem só lê: leitura não espera a vez de ninguém.</summary>
    public async Task<PlayerMoment> NowAsync(VenueId venue, CancellationToken ct) =>
        At(await venues.GetRulesAsync(venue, ct).ConfigureAwait(false));

    /// <summary>
    /// Uma operação por bar de cada vez: espera a vez, lê o relógio, faz o que tem a fazer e grava a linha do bar no fim. A
    /// fila e o catálogo gravam por conta própria, na hora: se algo falha depois deles, a linha fica como estava e a TV repete
    /// a batida. Nenhum outro módulo chama este, então quem tem a vez da fila nunca espera por esta.
    /// </summary>
    // TResult, e não T: com o mesmo nome do VenueNight da fila, o ArchUnitNET confunde os dois e a ARQ-01 acusa a fila.
    public async Task<TResult> RunAsync<TResult>(VenueId venue, Func<Player, PlayerMoment, Task<TResult>> act, CancellationToken ct)
    {
        var rules = await venues.GetRulesAsync(venue, ct).ConfigureAwait(false);
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // O que uma operação anterior deste escopo carregou pode ter mudado: sem limpar, o EF devolveria a versão velha.
            db.ChangeTracker.Clear();
            var player = await db.LockPlayerAsync(venue, ct).ConfigureAwait(false);

            // O relógio só é lido com a vez: assim a hora segue a ordem das operações.
            var result = await act(player, At(rules)).ConfigureAwait(false);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return result;
        }
    }

    // O Postgres guarda microssegundos: sem o corte, a hora de agora seria diferente da lida depois.
    private PlayerMoment At(VenueRules rules)
    {
        var now = time.GetUtcNow();
        return new PlayerMoment(rules, now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond)));
    }
}
