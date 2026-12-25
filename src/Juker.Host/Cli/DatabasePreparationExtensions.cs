namespace Juker.Host.Cli;

/// <summary>Encaixe da preparação do banco na subida; a SPEC-0034 preenche.</summary>
internal static class DatabasePreparationExtensions
{
    public static Task PrepareDatabaseAsync(this WebApplication app) => Task.CompletedTask;
}
