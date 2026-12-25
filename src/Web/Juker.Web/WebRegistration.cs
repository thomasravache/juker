using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Web;

/// <summary>Encaixe das telas no host (SPEC-0007).</summary>
public static class WebRegistration
{
    public static IServiceCollection AddJukerWeb(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddRazorComponents();
        services.AddSingleton<AssetLinks>();

        return services;
    }

    /// <summary>Mapeia as rotas de toda classe <see cref="IWebEndpoints"/> deste assembly.</summary>
    public static IEndpointRouteBuilder MapJukerWeb(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        // Sem token de formulário: a origem é conferida antes, em toda requisição (SPEC-0009).
        var group = routes.MapGroup(string.Empty).DisableAntiforgery();
        foreach (var type in typeof(WebRegistration).Assembly.GetTypes().Where(IsEndpoints))
        {
            ((IWebEndpoints)Activator.CreateInstance(type)!).Map(group);
        }

        return routes;
    }

    private static bool IsEndpoints(Type type) =>
        type is { IsClass: true, IsAbstract: false }
        && type.IsAssignableTo(typeof(IWebEndpoints))
        && type.GetConstructor(Type.EmptyTypes) is not null;
}
