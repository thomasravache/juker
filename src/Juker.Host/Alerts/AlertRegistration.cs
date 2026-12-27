using Juker.Infrastructure.Telemetry;

namespace Juker.Host.Alerts;

/// <summary>Encaixe dos avisos no <c>Program.cs</c> (SPEC-0008).</summary>
internal static class AlertRegistration
{
    public static IServiceCollection AddJukerAlerts(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AlertOptions>(configuration.GetSection("Alerts"));
        services.AddSingleton<IAlertMonitor, AlertMonitor>();
        return services;
    }
}
