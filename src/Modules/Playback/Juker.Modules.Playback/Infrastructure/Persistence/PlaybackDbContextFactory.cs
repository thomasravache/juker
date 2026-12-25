using Juker.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Juker.Modules.Playback.Infrastructure.Persistence;

/// <summary>O contexto sem o host: é por aqui que o <c>dotnet ef</c> e o banco modelo dos testes acham as migrations.</summary>
internal sealed class PlaybackDbContextFactory : IDesignTimeDbContextFactory<PlaybackDbContext>
{
    private const string DesignConnectionString = "Host=localhost;Database=playback_design";

    public PlaybackDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PlaybackDbContext>()
            .UseNpgsql(DesignConnectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", PlaybackDbContext.SchemaName))
            .Options;
        return new PlaybackDbContext(options, new FixedTenantContext(null));
    }
}
