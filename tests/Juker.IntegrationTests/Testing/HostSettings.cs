using Microsoft.AspNetCore.Hosting;

namespace Juker.IntegrationTests.Testing;

/// <summary>
/// Configuração de quem sobe o host real sem a <c>JukerApiFactory</c>: a do AppHost e as chaves que o host exige ou que
/// fariam trabalho na subida (migrations e tarefas diárias).
/// </summary>
internal static class HostSettings
{
    /// <summary>Connection string válida para host que não chega a consultar o banco.</summary>
    public const string UnusedConnectionString = "Host=localhost;Database=juker;Username=juker;Password=juker";

    public static IWebHostBuilder UseJukerSettings(this IWebHostBuilder builder, string environment, string connectionString = UnusedConnectionString)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:juker", connectionString);
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("DailyJobs:Enabled", "false");

        // Nestes o Juker roda publicado, sem a rota que o host do build cria para arquivo novo em wwwroot e que troca 404 por
        // 405. Em Testing e E2E quem desliga a chave é o Program.cs, e o teste tem de ver se ele deixou de desligar.
        if (environment is "Staging" or "Production")
        {
            builder.UseSetting("ReloadStaticAssetsAtRuntime", "false");
        }

        if (string.Equals(environment, "Production", StringComparison.Ordinal))
        {
            builder.UseSetting("Juker:PublicUrl", "https://juker.test");
            builder.UseSetting("Juker:Contact", "teste");
        }

        return builder;
    }
}
