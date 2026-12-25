using Juker.Modules.Sessions.Contracts;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Modules.Sessions;

/// <summary>Ponto de registro do módulo Sessions no host (chamado pelo ModuleCatalog do Juker.Host).</summary>
public static class SessionsModule
{
    /// <summary>Registra a interface do <c>.Contracts</c>.</summary>
    public static IServiceCollection AddSessionsModule(this IServiceCollection s, IConfiguration c)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(c);

        s.AddScoped<ISessionsModule, SessionsFacade>();
        return s;
    }

    /// <summary>Mapeia os endpoints do módulo. Ainda sem slices: nenhuma rota.</summary>
    public static IEndpointRouteBuilder MapSessionsEndpoints(this IEndpointRouteBuilder e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return e;
    }
}
