using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>A conexão de quem pede, que o servidor de teste não tem: de que endereço vem e se foi embora no meio.</summary>
internal sealed class ConnectionStub : IStartupFilter, IDisposable
{
    private readonly CancellationTokenSource _gone = new();

    public IPAddress Address { get; set; } = IPAddress.Parse("203.0.113.7");

    /// <summary>A pessoa fecha a página: o pedido em andamento é cancelado, e os seguintes também.</summary>
    public Task LeaveAsync() => _gone.CancelAsync();

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((http, following) =>
        {
            http.Connection.RemoteIpAddress = Address;
            http.RequestAborted = _gone.Token;
            return following(http);
        });
        next(app);
    };

    public void Dispose() => _gone.Dispose();
}
