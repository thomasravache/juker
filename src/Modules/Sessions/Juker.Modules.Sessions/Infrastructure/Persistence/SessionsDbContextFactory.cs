using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Juker.Modules.Sessions.Infrastructure.Persistence;

/// <summary>O contexto sem o host: é por aqui que o <c>dotnet ef</c> e o banco modelo dos testes acham as migrations.</summary>
internal sealed class SessionsDbContextFactory : IDesignTimeDbContextFactory<SessionsDbContext>
{
    private const string DesignConnectionString = "Host=localhost;Database=sessions_design";

    public SessionsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SessionsDbContext>()
            .UseNpgsql(DesignConnectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", SessionsDbContext.SchemaName))
            .Options;
        return new SessionsDbContext(options, new FixedTenantContext(null));
    }
}
