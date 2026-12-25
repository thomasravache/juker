using Juker.Infrastructure.Cli;

namespace Juker.Host.Cli;

/// <summary>Preparação do banco, na subida e antes de cada comando de administração (SPEC-0034).</summary>
internal static class DatabasePreparationExtensions
{
    /// <summary>Aplica as migrations dos módulos, a não ser com <c>Database:MigrateOnStartup</c> falsa.</summary>
    public static Task PrepareDatabaseAsync(this WebApplication app) =>
        app.Configuration.GetValue("Database:MigrateOnStartup", defaultValue: true)
            ? app.Services.GetRequiredService<DatabaseUpdater>().UpdateAsync(CancellationToken.None)
            : Task.CompletedTask;
}
