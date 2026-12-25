using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Juker.Infrastructure.Jobs;

/// <summary>Registro das tarefas diárias dos módulos.</summary>
public static class DailyJobRegistration
{
    // O descritor deixa a rodada criar uma tarefa por vez, cada uma no seu escopo, sem criar as outras junto.
    public static IServiceCollection AddDailyJob<T>(this IServiceCollection services)
        where T : class, IDailyJob
    {
        services.TryAddScoped<T>();
        return services.AddSingleton(new DailyJobDescriptor(typeof(T)));
    }
}
