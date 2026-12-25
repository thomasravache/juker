using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Juker.Modules.Venues.Infrastructure.Persistence;

/// <summary>O contexto sem o host: é por aqui que o <c>dotnet ef</c> e o banco modelo dos testes acham as migrations.</summary>
internal sealed class VenuesDbContextFactory : IDesignTimeDbContextFactory<VenuesDbContext>
{
    private const string DesignConnectionString = "Host=localhost;Database=venues_design";

    public VenuesDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<VenuesDbContext>()
            .UseNpgsql(DesignConnectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", VenuesDbContext.SchemaName))
            .Options;
        return new VenuesDbContext(options, new FixedTenantContext(null));
    }
}
