using Juker.Infrastructure;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace TestModules.Outbox.Plain;

/// <summary>DbContext do módulo de teste sem outbox (schema <c>plain_test</c>), com um filtro próprio além do filtro por bar.</summary>
public sealed class PlainTestDbContext(DbContextOptions<PlainTestDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, SchemaName)
{
    public const string SchemaName = "plain_test";

    /// <summary>Nome do filtro do módulo que esconde os itens removidos.</summary>
    public const string RemovedFilter = "Removed";

    public DbSet<PlainItem> Items => Set<PlainItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        var item = modelBuilder.Entity<PlainItem>();
        item.HasKey(entity => entity.Id);
        item.Property(entity => entity.VenueId).HasConversion(venue => venue.Value, value => new VenueId(value));
        item.Property(entity => entity.Name).HasMaxLength(200);
        item.Ignore(entity => entity.IntegrationEvents);
        item.HasQueryFilter(RemovedFilter, entity => !entity.Removed);
    }
}
