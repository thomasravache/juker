using Microsoft.Extensions.DependencyInjection;

namespace Juker.Infrastructure.Cli;

/// <summary>Registro dos comandos de administração dos módulos.</summary>
public static class AdminCommandRegistration
{
    public static IServiceCollection AddAdminCommand<T>(this IServiceCollection services)
        where T : class, IAdminCommand => services.AddScoped<IAdminCommand, T>();
}
