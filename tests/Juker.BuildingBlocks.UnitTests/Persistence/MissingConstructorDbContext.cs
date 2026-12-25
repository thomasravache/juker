using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Juker.BuildingBlocks.UnitTests.Persistence;

/// <summary>Módulo sem o construtor que o kit pede: falta o <see cref="ITenantContext"/>.</summary>
public sealed class MissingConstructorDbContext(DbContextOptions<MissingConstructorDbContext> options)
    : ModuleDbContext(options, new FixedTenantContext(null), "unit_test");
