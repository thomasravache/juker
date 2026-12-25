using System.Collections.Concurrent;
using Juker.TestKit.E2E;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Juker.E2ETests.Harness;

/// <summary>Servidor HTTP local no papel do Juker: anota cada pedido e devolve, na ordem, as respostas que o teste escreveu.</summary>
internal sealed class ScriptedServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentQueue<ScriptedRequest> _requests;

    private ScriptedServer(WebApplication app, ConcurrentQueue<ScriptedRequest> requests, TestControlClient control)
    {
        _app = app;
        _requests = requests;
        Control = control;
    }

    /// <summary>O cliente da API de teste apontado para este servidor.</summary>
    public TestControlClient Control { get; }

    public IReadOnlyList<ScriptedRequest> Requests => [.. _requests];

    public static async Task<ScriptedServer> StartAsync((int Status, string Body)[] answers, CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddHttpClient();

        var app = builder.Build();
        var requests = new ConcurrentQueue<ScriptedRequest>();
        var left = new ConcurrentQueue<(int Status, string Body)>(answers);
        app.Run(async context =>
        {
            using var reader = new StreamReader(context.Request.Body);
            var body = await reader.ReadToEndAsync(context.RequestAborted);
            requests.Enqueue(new ScriptedRequest(
                $"{context.Request.Method} {context.Request.Path}", body, context.Request.Headers.Cookie.ToString()));
            var (status, answer) = left.TryDequeue(out var scripted) ? scripted : (StatusCodes.Status418ImATeapot, "");
            context.Response.StatusCode = status;
            if (answer.Length > 0)
            {
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(answer, context.RequestAborted);
            }
        });

        await app.StartAsync(cancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var client = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient();
        client.BaseAddress = new Uri(address);
        return new ScriptedServer(app, requests, new TestControlClient(client));
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
