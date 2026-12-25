using System.Buffers.Binary;
using Juker.Infrastructure;
using Juker.Modules.Sessions.Domain;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Sessions.Infrastructure.Persistence;

/// <summary>O segredo de cada bar e as entradas dos clientes (schema <c>sessions</c>).</summary>
internal sealed class SessionsDbContext(DbContextOptions<SessionsDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, SchemaName)
{
    public const string SchemaName = "sessions";

    // Número qualquer, sempre o mesmo. Com o do bar, forma uma trava de dois números, que no Postgres nunca é a mesma que
    // uma de um número só, como as de Venues e da atualização do banco.
    private const int VenueLockKey = 130_013;

    private static readonly string[] TenantFilter = ["Tenant"];

    public DbSet<VenueSecret> Secrets => Set<VenueSecret>();

    public DbSet<GuestEntry> Entries => Set<GuestEntry>();

    /// <summary>As entradas de todos os bares, para quem só tem o código da sessão e para a limpeza diária (ADR-0022).</summary>
    public IQueryable<GuestEntry> EntriesOfAllVenues => Entries.IgnoreQueryFilters(TenantFilter);

    /// <summary>
    /// Espera a vez no bar até o fim da transação: entrar, recomeçar e sortear o primeiro segredo acontecem um de cada vez.
    /// Quem chama só faz com a vez o que depende dela.
    /// </summary>
    public Task WaitForTurnAsync(VenueId venue, CancellationToken ct)
    {
        // Os 4 últimos bytes do ID, que são sorteados. Dois bares com o mesmo número só esperariam um pelo outro.
        var venueKey = BinaryPrimitives.ReadInt32LittleEndian(venue.Value.ToByteArray().AsSpan(12));
        return Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({VenueLockKey}, {venueKey})", ct);
    }

    /// <summary>O segredo do bar da requisição como está no banco agora; nulo se ninguém precisou dele ainda.</summary>
    public Task<byte[]?> ReadSecretAsync(CancellationToken ct) => Secrets.Select(secret => secret.Value).SingleOrDefaultAsync(ct);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<VenueSecret>(secret =>
        {
            secret.HasKey(entity => entity.VenueId);
            secret.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
        });

        modelBuilder.Entity<GuestEntry>(entry =>
        {
            entry.HasKey(entity => entity.Id);
            entry.Property(entity => entity.VenueId).HasConversion(id => id.Value, value => new VenueId(value));
            entry.HasIndex(entity => entity.TokenHash).IsUnique();
            entry.HasIndex(entity => new { entity.VenueId, entity.DeviceId, entity.Night });
        });
    }
}
