using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

/// <summary>Módulo cujo construtor falha.</summary>
public sealed class BrokenConstructorDbContext : ModuleDbContext
{
    public BrokenConstructorDbContext(DbContextOptions<BrokenConstructorDbContext> options, ITenantContext tenant)
        : base(options, tenant, "unit_test") =>
        throw new InvalidOperationException("schema faltando");
}
