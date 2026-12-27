using Juker.Infrastructure;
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

                // O padrão do banco é dos bares que já existem. O valor vai sempre no INSERT: sem isso, o EF trocaria o 0 por 5.
                rules.Property(entity => entity.ExternalSearchesPerComanda).HasDefaultValue(5).ValueGeneratedNever();

                // Esqueleto do contrato (SPEC-0019): sai junto com a migration que cria a coluna.
                rules.Ignore(entity => entity.VotesToRemove);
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
    }
}
