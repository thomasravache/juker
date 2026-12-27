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

    // Número qualquer, sempre o mesmo: é por ele que se espera quem cria, apaga ou veta músicas.
    private const long ImportLockKey = 150_015;

    // Outro número, também sempre o mesmo: a vez de contar a cota das buscas, que é do servidor inteiro.
    private const long SearchLockKey = 140_014;

    private static readonly string[] TenantFilter = ["Tenant"];

    /// <summary>As músicas. O catálogo é um só para todos os bares, por isso não tem o filtro por bar (ADR-0022).</summary>
    public DbSet<Media> Media => Set<Media>();

    public DbSet<HousePlaylistEntry> HousePlaylist => Set<HousePlaylistEntry>();

    public DbSet<MediaBan> MediaBans => Set<MediaBan>();

    public DbSet<ExternalSearch> ExternalSearches => Set<ExternalSearch>();

    public DbSet<SavedResult> SavedResults => Set<SavedResult>();

    public DbSet<SentSearch> SentSearches => Set<SentSearch>();

    public DbSet<ExternalRefusal> ExternalRefusals => Set<ExternalRefusal>();

    /// <summary>As buscas das comandas de todos os bares, só para a limpeza diária (ADR-0022).</summary>
    public IQueryable<ExternalSearch> ExternalSearchesOfAllVenues => ExternalSearches.IgnoreQueryFilters(TenantFilter);

    /// <summary>Os resultados guardados, que valem para todos os bares (ADR-0022).</summary>
    public IQueryable<SavedResult> SavedResultsOfAllVenues => SavedResults.IgnoreQueryFilters(TenantFilter);

    /// <summary>As buscas que saíram, de todos os bares: a cota é do servidor inteiro (ADR-0022).</summary>
    public IQueryable<SentSearch> SentSearchesOfAllVenues => SentSearches.IgnoreQueryFilters(TenantFilter);

    /// <summary>Os vetos de todos os bares, só para a limpeza diária não apagar a música que algum deles vetou (ADR-0022).</summary>
    public IQueryable<MediaBan> MediaBansOfAllVenues => MediaBans.IgnoreQueryFilters(TenantFilter);

    /// <summary>
    /// As músicas como o bar da requisição as vê, já no formato do contrato, menos a miniatura: ela não vem do banco, e a
    /// busca lê muito mais músicas do que mostra. Entram as de fora do catálogo, menos as que perderam os dados.
    /// </summary>
    public IQueryable<MediaItem> Items => ToItems(Media.Where(media => media.Duration > TimeSpan.Zero));

    /// <summary>Só as do catálogo do bar, que uma pessoa importou.</summary>
    public IQueryable<MediaItem> CatalogItems => ToItems(Media.Where(media => !media.IsExternal));

    /// <summary>
    /// Espera a vez até o fim da transação: importação, resposta de busca, conferência, veto e limpeza não disputam as mesmas músicas.
    /// </summary>
    public Task WaitForOtherImportsAsync(CancellationToken ct) =>
        Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ImportLockKey})", ct);

    /// <summary>Espera a vez até o fim da transação: a conta da cota e a vaga gravada são uma operação só, em qualquer processo.</summary>
    public Task WaitForOtherSearchesAsync(CancellationToken ct) =>
        Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({SearchLockKey})", ct);

    /// <summary>O bar deixa de aceitar músicas de fora. Repetir não é erro.</summary>
    public Task<int> RefuseExternalsAsync(VenueId venue, CancellationToken ct) => Database.ExecuteSqlAsync(
        $"INSERT INTO catalog.external_refusals (venue_id) VALUES ({venue.Value}) ON CONFLICT DO NOTHING", ct);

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
            // A versão anterior, que não conhece a coluna, ainda pode gravar músicas depois de uma volta.
            media.Property(entity => entity.CheckedAt).HasDefaultValueSql("now()");
            media.Property(entity => entity.LastTitle).HasMaxLength(Domain.Media.MaxTextLength);
            media.Property(entity => entity.LastChannel).HasMaxLength(Domain.Media.MaxTextLength);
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

        modelBuilder.Entity<ExternalSearch>(search =>
        {
            search.HasKey(entity => entity.Id);
            search.Property(entity => entity.Id).ValueGeneratedNever();
            search.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            search.HasIndex(entity => new { entity.VenueId, entity.Night, entity.Comanda });
        });

        modelBuilder.Entity<SavedResult>(result =>
        {
            result.HasKey(entity => entity.Key);
            result.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
        });

        modelBuilder.Entity<SentSearch>(sent =>
        {
            sent.HasKey(entity => entity.Id);
            sent.Property(entity => entity.Id).ValueGeneratedNever();
            sent.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            sent.HasIndex(entity => entity.SentAt);
        });

        modelBuilder.Entity<ExternalRefusal>(refusal =>
        {
            refusal.HasKey(entity => entity.VenueId);
            refusal.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
        });
    }

    private IQueryable<MediaItem> ToItems(IQueryable<Media> songs) => songs.Select(media => new MediaItem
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
}
