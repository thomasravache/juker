using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.IntegrationTests.Testing;

/// <summary>Registro das rotas de prova nos serviços do host de teste.</summary>
internal static class ProbeRoutesExtensions
{
    public static IServiceCollection AddProbeRoutes(this IServiceCollection services, Action<IEndpointRouteBuilder> map) =>
        services.AddSingleton<IStartupFilter>(new ProbeRoutesFilter(map));
}
