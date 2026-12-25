using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Juker.Modules.Catalog.Infrastructure.Persistence;

/// <summary>O contexto sem o host: é por aqui que o <c>dotnet ef</c> e o banco modelo dos testes acham as migrations.</summary>
internal sealed class CatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    private const string DesignConnectionString = "Host=localhost;Database=catalog_design";

    public CatalogDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql(DesignConnectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", CatalogDbContext.SchemaName))
            .Options;
        return new CatalogDbContext(options, new FixedTenantContext(null));
    }
}
