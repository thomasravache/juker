using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Domain;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Infrastructure.Persistence;

/// <summary>Bares, equipe e sessões do painel (schema <c>venues</c>).</summary>
internal sealed class VenuesDbContext(DbContextOptions<VenuesDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, SchemaName)
{
    public const string SchemaName = "venues";

    // Número qualquer, sempre o mesmo: é por ele que os comandos se esperam.
    private const long CommandLockKey = 110_011;

    private static readonly string[] TenantFilter = ["Tenant"];

    /// <summary>Os bares. São o próprio dono dos dados, por isso não têm o filtro por bar.</summary>
    public DbSet<Venue> Venues => Set<Venue>();

    public DbSet<StaffMember> Staff => Set<StaffMember>();

    public DbSet<PanelSession> Sessions => Set<PanelSession>();

    public DbSet<TermsAcceptance> TermsAcceptances => Set<TermsAcceptance>();

    /// <summary>A equipe de todos os bares, para quem só tem o usuário ou o código da sessão (ADR-0022).</summary>
    public IQueryable<StaffMember> StaffOfAllVenues => Staff.IgnoreQueryFilters(TenantFilter);

    /// <summary>As sessões de todos os bares, para quem só tem o código delas e para a limpeza diária (ADR-0022).</summary>
    public IQueryable<PanelSession> SessionsOfAllVenues => Sessions.IgnoreQueryFilters(TenantFilter);

    /// <summary>
    /// Espera a vez até o fim da transação. Com um comando por vez, dois iguais ao mesmo tempo dão no mesmo que um depois do
    /// outro, sem esbarrar nas restrições do banco.
    /// </summary>
    public Task WaitForOtherCommandsAsync(CancellationToken ct) =>
        Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CommandLockKey})", ct);

    /// <summary>
    /// Grava o aceite desta versão dos termos, se o bar ainda não tem um, e devolve se gravou. Num comando só, dois aceites ao
    /// mesmo tempo não são erro: fica o primeiro.
    /// </summary>
    public async Task<bool> AcceptTermsAsync(VenueId venue, int version, string name, DateTimeOffset now, CancellationToken ct) =>
        await Database.ExecuteSqlAsync(
            $"""
            INSERT INTO venues.terms_acceptances (venue_id, version, accepted_by, accepted_at)
            VALUES ({venue.Value}, {version}, {name}, {now})
            ON CONFLICT DO NOTHING
            """,
            ct).ConfigureAwait(false) > 0;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Venue>(venue =>
        {
            venue.HasKey(entity => entity.Id);
            venue.Property(entity => entity.Id).HasConversion(id => id.Value, value => new VenueId(value));
            venue.Property(entity => entity.Slug).HasMaxLength(40);
            venue.HasIndex(entity => entity.Slug).IsUnique();
            venue.Property(entity => entity.Name).HasMaxLength(60);
            venue.OwnsOne(entity => entity.Rules, rules =>
            {
                rules.Property(entity => entity.TimeZoneId).HasMaxLength(60);

                // O padrão do banco é dos bares que já existem. O valor vai sempre no SQL: sem isso, o EF trocaria o 0 por 5 e não
                // gravaria o karaokê religado.
                rules.Property(entity => entity.ExternalSearchesPerComanda).HasDefaultValue(5).ValueGeneratedNever();
                rules.Property(entity => entity.VotesToRemove).HasDefaultValue(5).ValueGeneratedNever();
                rules.Property(entity => entity.Karaoke).HasDefaultValue(true).ValueGeneratedNever();
                rules.Property(entity => entity.Genres).HasDefaultValue(Genres.None).ValueGeneratedNever();
                rules.Property(entity => entity.ExternalSongsOfAnyGenre).HasDefaultValue(false).ValueGeneratedNever();
            });
            venue.Navigation(entity => entity.Rules).IsRequired();
        });

        modelBuilder.Entity<StaffMember>(person =>
        {
            person.HasKey(entity => entity.Id);
            person.Property(entity => entity.Id).ValueGeneratedNever();
            person.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            person.HasOne<Venue>().WithMany().HasForeignKey(entity => entity.VenueId);
            person.Property(entity => entity.UserName).HasMaxLength(40);
            person.HasIndex(entity => entity.UserName).IsUnique();
            person.Property(entity => entity.Name).HasMaxLength(60);
        });

        modelBuilder.Entity<PanelSession>(session =>
        {
            session.HasKey(entity => entity.TokenHash);
            session.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            session.HasOne<StaffMember>().WithMany().HasForeignKey(entity => entity.StaffId);
        });

        modelBuilder.Entity<TermsAcceptance>(acceptance =>
        {
            acceptance.HasKey(entity => new { entity.VenueId, entity.Version });
            acceptance.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            acceptance.HasOne<Venue>().WithMany().HasForeignKey(entity => entity.VenueId);
            acceptance.Property(entity => entity.AcceptedBy).HasMaxLength(60);
        });
    }
}
