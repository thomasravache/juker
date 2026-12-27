using Juker.Infrastructure.Telemetry;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Console;
using Npgsql;

namespace Juker.Host.Alerts;

/// <summary>O console em JSON, sem os segredos, fora de <c>Development</c> (SPEC-0008).</summary>
internal static class LogRegistration
{
    public static WebApplicationBuilder AddJukerLog(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton(services => new LogRedactor(SecretsOf(services.GetRequiredService<IConfiguration>())));
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ConsoleFormatter, JsonLogFormatter>());
        if (!builder.Environment.IsDevelopment())
        {
            builder.Services.Configure<ConsoleLoggerOptions>(options => options.FormatterName = JsonLogFormatter.FormatterName);
        }

        return builder;
    }

    private static IEnumerable<string> SecretsOf(IConfiguration configuration) =>
        new[] { configuration["Alerts:WebhookUrl"], configuration["YouTube:ApiKey"], PasswordOf(configuration.GetConnectionString("juker")) }
            .OfType<string>()
            .Select(secret => secret.Trim());

    private static string? PasswordOf(string? connectionString)
    {
        try
        {
            return new NpgsqlConnectionStringBuilder(connectionString).Password;
        }
        catch (ArgumentException)
        {
            // Texto que o Npgsql não entende: não dá para saber onde está a senha, então ele inteiro é segredo.
            return connectionString;
        }
    }
}
