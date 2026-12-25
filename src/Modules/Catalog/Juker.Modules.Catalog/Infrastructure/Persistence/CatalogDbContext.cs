using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Infrastructure.Persistence;

/// <summary>As músicas, a playlist da casa e os vetos de cada bar (schema <c>catalog</c>).</summary>
internal sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, SchemaName)
{
    public const string SchemaName = "catalog";

    // Número qualquer, sempre o mesmo: é por ele que as importações se esperam.
    private const long ImportLockKey = 150_015;

    /// <summary>As músicas. O catálogo é um só para todos os bares, por isso não tem o filtro por bar (ADR-0022).</summary>
    public DbSet<Media> Media => Set<Media>();

    public DbSet<HousePlaylistEntry> HousePlaylist => Set<HousePlaylistEntry>();

    public DbSet<MediaBan> MediaBans => Set<MediaBan>();

    /// <summary>
    /// As músicas como o bar da requisição as vê, já no formato do contrato, menos a miniatura: ela não vem do banco, e a
    /// busca lê muito mais músicas do que mostra.
    /// </summary>
    public IQueryable<MediaItem> Items => Media.Select(media => new MediaItem
    {
        MediaId = media.Id,
        Provider = VideoProvider.Name,
        ExternalId = media.ExternalId,
        Title = media.Title,
        Artist = media.Artist,
        Kind = media.Kind,
        Duration = media.Duration,
        Playable = media.Available && !MediaBans.Any(ban => ban.MediaId == media.Id),
    });

    /// <summary>Espera a vez até o fim da transação: com uma importação por vez, duas não disputam as mesmas linhas.</summary>
    public Task WaitForOtherImportsAsync(CancellationToken ct) =>
        Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ImportLockKey})", ct);

    /// <summary>Veta a música no bar. Num comando só, repetir, vetar duas vezes ao mesmo tempo ou mandar um ID desconhecido não é erro.</summary>
    public Task<int> BanAsync(VenueId venue, Guid mediaId, CancellationToken ct) => Database.ExecuteSqlAsync(
        $"""
        INSERT INTO catalog.media_bans (venue_id, media_id)
        SELECT {venue.Value}, id FROM catalog.media WHERE id = {mediaId}
        ON CONFLICT DO NOTHING
        """,
        ct);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Media>(media =>
        {
            media.HasKey(entity => entity.Id);
            media.Property(entity => entity.Id).ValueGeneratedNever();
            media.Property(entity => entity.ExternalId).HasMaxLength(20);
            media.HasIndex(entity => entity.ExternalId).IsUnique();
            media.Property(entity => entity.Title).HasMaxLength(Domain.Media.MaxTextLength);
            media.Property(entity => entity.Artist).HasMaxLength(Domain.Media.MaxTextLength);
            media.Property(entity => entity.Kind).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<HousePlaylistEntry>(entry =>
        {
            entry.HasKey(entity => new { entity.VenueId, entity.MediaId });
            entry.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            entry.HasOne<Media>().WithMany().HasForeignKey(entity => entity.MediaId);
        });

        modelBuilder.Entity<MediaBan>(ban =>
        {
            ban.HasKey(entity => new { entity.VenueId, entity.MediaId });
            ban.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            ban.HasOne<Media>().WithMany().HasForeignKey(entity => entity.MediaId);
        });
    }
}
