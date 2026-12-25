using Juker.Infrastructure;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

/// <summary>Módulo de teste com objeto na mesma tabela e índice sobre o bar.</summary>
public sealed class NamingDbContext(DbContextOptions<NamingDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, "unit_test")
{
    public DbSet<NamingItem> Items => Set<NamingItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        var item = modelBuilder.Entity<NamingItem>();
        item.Property(entity => entity.VenueId).HasConversion(venue => venue.Value, value => new VenueId(value));
        item.OwnsOne(entity => entity.Settings);
        item.HasIndex(entity => entity.VenueId);
    }
}
