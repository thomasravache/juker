using Juker.Infrastructure.Cli;
using Juker.Infrastructure.Telemetry;

namespace Juker.Host.Alerts;

/// <summary>Encaixe dos avisos no <c>Program.cs</c> (SPEC-0008).</summary>
internal static class AlertRegistration
{
    public static IServiceCollection AddJukerAlerts(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AlertOptions>(options =>
        {
            options.WebhookUrl = configuration["Alerts:WebhookUrl"];

            // Vazia vale como ausente, e o Bind não aceita um bool vazio.
            if (configuration["Alerts:MonitorEnabled"] is { Length: > 0 } enabled)
            {
                options.MonitorEnabled = bool.Parse(enabled);
            }
        });

        // Quem conta o tempo é o AlertSender. O endereço é segredo: sem os logs do HttpClient e, sem o propagador, sem o trace
        // dele, que levaria o endereço inteiro.
        services.AddHttpClient(AlertSender.ClientName, http => http.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ActivityHeadersPropagator = null })
            .RemoveAllLoggers();

        services.AddSingleton<AlertSender>();
        services.AddSingleton<ServerErrorAlerts>();
        services.AddSingleton<IAlertMonitor, AlertMonitor>();
        services.AddHostedService<AlertLoop>();
        services.AddAdminCommand<TestAlertCommand>();
        return services;
    }
}
