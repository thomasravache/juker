using System.Buffers.Binary;
using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Infrastructure.Persistence;

/// <summary>As músicas e, de cada bar, a playlist da casa, os vetos e as buscas (schema <c>catalog</c>).</summary>
internal sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, SchemaName)
{
    public const string SchemaName = "catalog";

    // Número qualquer, sempre o mesmo: é por ele que se espera quem cria, apaga ou veta músicas.
    private const long ImportLockKey = 150_015;

    // Outro número, também sempre o mesmo: a vez de contar a cota das buscas, que é do servidor inteiro, e os links.
    private const long SearchLockKey = 140_014;

    // Mais um, da conta das buscas sem resultado. Com o do bar, forma uma trava de dois números, que no Postgres nunca é a mesma
    // que uma de um número só.
    private const int MissLockKey = 390_039;

    private static readonly string[] TenantFilter = ["Tenant"];

    /// <summary>As músicas. O catálogo é um só para todos os bares, por isso não tem o filtro por bar (ADR-0022).</summary>
    public DbSet<Media> Media => Set<Media>();

    public DbSet<HousePlaylistEntry> HousePlaylist => Set<HousePlaylistEntry>();

    public DbSet<MediaBan> MediaBans => Set<MediaBan>();

    public DbSet<ExternalSearch> ExternalSearches => Set<ExternalSearch>();

    public DbSet<PastedLink> PastedLinks => Set<PastedLink>();

    public DbSet<SavedResult> SavedResults => Set<SavedResult>();

    public DbSet<SentSearch> SentSearches => Set<SentSearch>();

    public DbSet<ExternalRefusal> ExternalRefusals => Set<ExternalRefusal>();

    public DbSet<MissedSearch> MissedSearches => Set<MissedSearch>();

    /// <summary>As buscas das comandas de todos os bares, só para a limpeza diária (ADR-0022).</summary>
    public IQueryable<ExternalSearch> ExternalSearchesOfAllVenues => ExternalSearches.IgnoreQueryFilters(TenantFilter);

    /// <summary>Os links das comandas de todos os bares, só para a limpeza diária (ADR-0022).</summary>
    public IQueryable<PastedLink> PastedLinksOfAllVenues => PastedLinks.IgnoreQueryFilters(TenantFilter);

    /// <summary>Os resultados guardados, que valem para todos os bares (ADR-0022).</summary>
    public IQueryable<SavedResult> SavedResultsOfAllVenues => SavedResults.IgnoreQueryFilters(TenantFilter);

    /// <summary>As buscas que saíram, de todos os bares: a cota é do servidor inteiro (ADR-0022).</summary>
    public IQueryable<SentSearch> SentSearchesOfAllVenues => SentSearches.IgnoreQueryFilters(TenantFilter);

    /// <summary>Os vetos de todos os bares, só para a limpeza diária não apagar a música que algum deles vetou (ADR-0022).</summary>
    public IQueryable<MediaBan> MediaBansOfAllVenues => MediaBans.IgnoreQueryFilters(TenantFilter);

    /// <summary>As buscas sem resultado de todos os bares, só para a limpeza diária (ADR-0022).</summary>
    public IQueryable<MissedSearch> MissedSearchesOfAllVenues => MissedSearches.IgnoreQueryFilters(TenantFilter);

    /// <summary>
    /// As músicas como o bar da requisição as vê, com o que a <see cref="RequestRule"/> olha. O <see cref="KnownSong.Item"/> já está
    /// no formato do contrato, menos a miniatura: ela não vem do banco, e a busca lê muito mais músicas do que mostra. Entram as de
    /// fora do catálogo, menos as que perderam os dados.
    /// </summary>
    public IQueryable<KnownSong> Songs => ToSongs(Media.Where(media => media.Duration > TimeSpan.Zero));

    /// <summary>Só as do catálogo do bar, que uma pessoa importou.</summary>
    public IQueryable<KnownSong> CatalogSongs => ToSongs(Media.Where(media => !media.IsExternal));

    /// <summary>A playlist da casa do bar da requisição, na ordem dela, só com o que toca lá.</summary>
    public IQueryable<KnownSong> HouseSongs => HousePlaylist
        .Join(Songs, entry => entry.MediaId, song => song.Item.MediaId, (entry, song) => new { entry.Position, Song = song })
        .Where(entry => entry.Song.Item.Playable)
        .OrderBy(entry => entry.Position)
        .Select(entry => entry.Song);

    /// <summary>
    /// Espera a vez até o fim da transação: importação, resposta de busca ou de link, conferência, veto e limpeza não disputam as mesmas músicas.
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

    /// <summary>Conta mais uma busca sem resultado. O texto novo só entra se a noite do bar ainda tem lugar.</summary>
    public async Task CountMissAsync(VenueId venue, DateOnly night, string text, CancellationToken ct)
    {
        var transaction = await Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // Uma por vez no bar, e a conta num comando depois da vez: junto com ela, não veria o texto que outra acabou de pôr.
            var venueKey = BinaryPrimitives.ReadInt32LittleEndian(venue.Value.ToByteArray().AsSpan(12));
            await Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({MissLockKey}, {venueKey})", ct).ConfigureAwait(false);
            await Database.ExecuteSqlAsync(
                $"""
                INSERT INTO catalog.missed_searches (venue_id, night, text, times)
                SELECT {venue.Value}, {night}, {text}, 1
                WHERE (SELECT count(*) FROM catalog.missed_searches WHERE venue_id = {venue.Value} AND night = {night}) < {MissedSearch.MaxPerNight}
                   OR EXISTS (SELECT 1 FROM catalog.missed_searches WHERE venue_id = {venue.Value} AND night = {night} AND text = {text})
                ON CONFLICT (venue_id, night, text) DO UPDATE SET times = missed_searches.times + 1
                """,
                ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
        }
    }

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

        modelBuilder.Entity<MissedSearch>(missed =>
        {
            missed.HasKey(entity => new { entity.VenueId, entity.Night, entity.Text });
            missed.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
        });

        ConfigureExternalSearches(modelBuilder);
    }

    // O que vem de fora do catálogo do bar (SPEC-0014, SPEC-0046).
    private static void ConfigureExternalSearches(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ExternalSearch>(search =>
        {
            search.HasKey(entity => entity.Id);
            search.Property(entity => entity.Id).ValueGeneratedNever();
            search.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            search.HasIndex(entity => new { entity.VenueId, entity.Night, entity.Comanda });
        });

        modelBuilder.Entity<PastedLink>(link =>
        {
            link.HasKey(entity => entity.Id);
            link.Property(entity => entity.Id).ValueGeneratedNever();
            link.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            link.HasIndex(entity => new { entity.VenueId, entity.Night, entity.Comanda });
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

    private IQueryable<KnownSong> ToSongs(IQueryable<Media> songs) => songs.Select(media => new KnownSong
    {
        Item = new MediaItem
        {
            MediaId = media.Id,
            Provider = VideoProvider.Name,
            ExternalId = media.ExternalId,
            Title = media.Title,
            Artist = media.Artist,
            Kind = media.Kind,
            Duration = media.Duration,
            Playable = media.Available && !MediaBans.Any(ban => ban.MediaId == media.Id),
        },
        Genres = media.Genres,
        IsExternal = media.IsExternal,
    });
}
