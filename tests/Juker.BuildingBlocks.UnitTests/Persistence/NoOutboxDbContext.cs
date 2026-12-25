using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

/// <summary>Módulo de teste que não pede outbox (schema <c>unit_test</c>).</summary>
public sealed class NoOutboxDbContext(DbContextOptions<NoOutboxDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant, "unit_test")
{
    public DbSet<Note> Notes => Set<Note>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Note>().Ignore(entity => entity.IntegrationEvents);
    }
}
