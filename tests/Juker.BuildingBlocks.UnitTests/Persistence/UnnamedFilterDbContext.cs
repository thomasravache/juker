using Juker.Infrastructure;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

/// <summary>Módulo que esqueceu de dar nome ao próprio filtro numa entidade de bar.</summary>
public sealed class UnnamedFilterDbContext(DbContextOptions<UnnamedFilterDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, "unit_test")
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);

        var item = modelBuilder.Entity<NamingItem>();
        item.Property(entity => entity.VenueId).HasConversion(venue => venue.Value, value => new VenueId(value));
        item.Ignore(entity => entity.Settings);
        item.HasQueryFilter(entity => entity.Id != Guid.Empty);
    }
}
