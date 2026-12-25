using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;

namespace Juker.IntegrationTests.Testing;

/// <summary>
/// Rotas de prova dos testes, em <c>/api/_prova</c>. Entram depois de o <c>Program.cs</c> montar tudo, para passarem por
/// todos os middlewares dele, e são anônimas para valerem também com a autorização ligada.
/// </summary>
internal sealed class ProbeRoutesFilter(Action<IEndpointRouteBuilder> map) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(endpoints => map(endpoints.MapGroup("/api/_prova").AllowAnonymous()));
    };
}
