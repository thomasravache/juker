using Juker.Infrastructure;
using Juker.Modules.Playback.Domain;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Playback.Infrastructure.Persistence;

/// <summary>A TV de cada bar (schema <c>playback</c>).</summary>
internal sealed class PlaybackDbContext(DbContextOptions<PlaybackDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, SchemaName)
{
    public const string SchemaName = "playback";

    private static readonly string[] TenantFilter = ["Tenant"];

    public DbSet<Player> Players => Set<Player>();

    /// <summary>As TVs de todos os bares, para quem só tem o código de uma (ADR-0022).</summary>
    public IQueryable<Player> PlayersOfAllVenues => Players.IgnoreQueryFilters(TenantFilter);

    /// <summary>
    /// Trava a linha do bar até o fim da transação e a devolve como está no banco agora. No primeiro uso do bar, a cria: quem
    /// chega junto espera a criação e usa a mesma linha.
    /// </summary>
    public async Task<Player> LockPlayerAsync(VenueId venue, CancellationToken ct)
    {
        if (await FindAsync().ConfigureAwait(false) is { } existing)
        {
            return existing;
        }

        await Database
            .ExecuteSqlAsync(
                $"""
                INSERT INTO playback.players (venue_id, position, failures, suspects)
                VALUES ({venue.Value}, INTERVAL '0', 0, ARRAY[]::uuid[])
                ON CONFLICT DO NOTHING
                """,
                ct)
            .ConfigureAwait(false);
        return await FindAsync().ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A linha do bar {venue.Value} não foi criada.");

        Task<Player?> FindAsync() => Players
            .FromSql($"SELECT * FROM playback.players WHERE venue_id = {venue.Value} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Player>(player =>
        {
            player.HasKey(entity => entity.VenueId);
            player.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            player.Property(entity => entity.Problem).HasConversion<string>().HasMaxLength(20);
            player.HasIndex(entity => entity.TokenHash).IsUnique();
        });
    }
}
