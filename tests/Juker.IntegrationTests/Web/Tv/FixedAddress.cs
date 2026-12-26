using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>Todo pedido vem deste endereço de rede; o servidor de teste não tem conexão de verdade.</summary>
internal sealed class FixedAddress(IPAddress address) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((http, following) =>
        {
            http.Connection.RemoteIpAddress = address;
            return following(http);
        });
        next(app);
    };
}
