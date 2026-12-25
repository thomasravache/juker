using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;

namespace Juker.IntegrationTests.Security;

/// <summary>Rotas de um teste só, com a política que ele escolher, depois de todos os middlewares do <c>Program.cs</c>.</summary>
internal sealed class RoutesFilter(Action<IEndpointRouteBuilder> map) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(map);
    };
}
