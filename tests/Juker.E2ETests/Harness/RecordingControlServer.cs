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

/// <summary>
/// Servidor HTTP local no papel do host E2E (SPEC-0031:IT-05): responde 204 a tudo e anota método, caminho e corpo.
/// </summary>
internal sealed class RecordingControlServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentQueue<string> _requests;

    private RecordingControlServer(WebApplication app, ConcurrentQueue<string> requests, TestControlClient control)
    {
        _app = app;
        _requests = requests;
        Control = control;
    }

    /// <summary>O cliente da API de teste apontado para este servidor.</summary>
    public TestControlClient Control { get; }

    public IReadOnlyList<string> Requests => [.. _requests];

    public static async Task<RecordingControlServer> StartAsync(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddHttpClient();

        var app = builder.Build();
        var requests = new ConcurrentQueue<string>();
        app.Run(async context =>
        {
            using var reader = new StreamReader(context.Request.Body);
            var body = await reader.ReadToEndAsync(context.RequestAborted);
            requests.Enqueue($"{context.Request.Method} {context.Request.Path} {body}".TrimEnd());
            context.Response.StatusCode = StatusCodes.Status204NoContent;
        });

        await app.StartAsync(cancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var client = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient();
        client.BaseAddress = new Uri(address);
        return new RecordingControlServer(app, requests, new TestControlClient(client));
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
