using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Um YouTube que derruba a primeira conexão e, da segunda em diante, responde uma playlist vazia.</summary>
internal sealed class DroppingServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private int _requests;

    private DroppingServer(WebApplication app) => _app = app;

    public int Requests => Volatile.Read(ref _requests);

    public Uri BaseUrl =>
        new(_app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single() + "/youtube/v3/");

    public static async Task<DroppingServer> StartAsync(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        var server = new DroppingServer(builder.Build());
        server._app.Run(server.AnswerAsync);
        await server._app.StartAsync(cancellationToken);
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private Task AnswerAsync(HttpContext context)
    {
        if (Interlocked.Increment(ref _requests) == 1)
        {
            context.Abort();
            return Task.CompletedTask;
        }

        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync("""{ "items": [] }""", context.RequestAborted);
    }
}
