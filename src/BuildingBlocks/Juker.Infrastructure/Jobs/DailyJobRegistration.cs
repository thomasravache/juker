using Microsoft.Extensions.DependencyInjection;

namespace Juker.Infrastructure.Jobs;

/// <summary>Registro das tarefas diárias dos módulos.</summary>
public static class DailyJobRegistration
{
    public static IServiceCollection AddDailyJob<T>(this IServiceCollection services)
        where T : class, IDailyJob => services.AddScoped<IDailyJob, T>();
}
