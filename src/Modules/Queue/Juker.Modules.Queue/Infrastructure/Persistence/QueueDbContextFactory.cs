using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Juker.Modules.Queue.Infrastructure.Persistence;

/// <summary>O contexto sem o host: é por aqui que o <c>dotnet ef</c> e o banco modelo dos testes acham as migrations.</summary>
internal sealed class QueueDbContextFactory : IDesignTimeDbContextFactory<QueueDbContext>
{
    private const string DesignConnectionString = "Host=localhost;Database=queue_design";

    public QueueDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<QueueDbContext>()
            .UseNpgsql(DesignConnectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", QueueDbContext.SchemaName))
            .Options;
        return new QueueDbContext(options, new FixedTenantContext(null));
    }
}
