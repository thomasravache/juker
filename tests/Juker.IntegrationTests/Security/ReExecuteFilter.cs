using Juker.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Juker.IntegrationTests.Security;

/// <summary>
/// Põe a conexão, em JSON, no lugar da página <c>/erro</c>, em que o <c>Program.cs</c> reexecuta a recusa sem corpo
/// (SPEC-0007). Assim o teste vê o que a segunda passada viu. A rota não mexe no status.
/// </summary>
internal sealed class ReExecuteFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);

        // A ordem -1 ganha da rota /erro do produto.
        app.UseEndpoints(routes => routes.Map("/erro", ReadConnection).AllowAnonymous().WithOrder(-1));
    };

    // O objeto volta sem TypedResults.Ok, que poria 200 por cima do status da recusa.
    private static ConnectionAnswer ReadConnection(HttpContext http) =>
        new(NetworkKey.Of(http.Connection.RemoteIpAddress), http.Request.Scheme, http.Request.Host.Value);

    private sealed record ConnectionAnswer(string Network, string Scheme, string? Host);
}
