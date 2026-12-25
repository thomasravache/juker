using Juker.Infrastructure;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TestModules.Outbox.Plain;

/// <summary>Fábrica de design (dotnet ef migrations add) do módulo sem outbox; os testes também a usam para preparar o banco.</summary>
public sealed class PlainTestDbContextFactory : IDesignTimeDbContextFactory<PlainTestDbContext>
{
    private const string DesignConnectionString = "Host=localhost;Database=plain_test_design";

    public PlainTestDbContext CreateDbContext(string[] args) => Create(DesignConnectionString, venue: null);

    /// <summary>Um contexto solto, fora do DI, no banco e no bar informados.</summary>
    public static PlainTestDbContext Create(string connectionString, VenueId? venue)
    {
        var options = new DbContextOptionsBuilder<PlainTestDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", PlainTestDbContext.SchemaName))
            .Options;
        return new PlainTestDbContext(options, new FixedTenantContext(venue));
    }
}
