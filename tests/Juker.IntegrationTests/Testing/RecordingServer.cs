using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Juker.IntegrationTests.Testing;

/// <summary>
/// Servidor HTTP local (Kestrel numa porta livre) que responde como o pacote visto de fora (SPEC-0006:IT-06): as duas páginas
/// públicas com 200, qualquer outro caminho com 404, até <c>/health/ready</c>. Registra todos os caminhos pedidos.
/// </summary>
internal sealed class RecordingServer : IAsyncDisposable
{
    private const string Home = "<p>Uma música de cada comanda por rodada. Ninguém paga para passar na frente.</p>";
    private const string Privacy = "<h1>Aviso de privacidade</h1>";
    private const string Html = "text/html; charset=utf-8";

    private readonly WebApplication _app;
    private readonly ConcurrentQueue<string> _paths;

    private RecordingServer(WebApplication app, ConcurrentQueue<string> paths, Uri baseUrl)
    {
        _app = app;
        _paths = paths;
        BaseUrl = baseUrl;
    }

    public Uri BaseUrl { get; }

    public IReadOnlyList<string> Paths => [.. _paths];

    /// <param name="homeStatus">O status da página inicial: 500 faz o papel do ambiente quebrado.</param>
    /// <param name="cancellationToken">O cancelamento do teste.</param>
    public static async Task<RecordingServer> StartAsync(int homeStatus, CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        var app = builder.Build();
        var paths = new ConcurrentQueue<string>();
        app.Use((context, next) =>
        {
            paths.Enqueue(context.Request.Path.Value ?? string.Empty);
            return next(context);
        });
        app.MapGet("/", () => Results.Text(Home, Html, statusCode: homeStatus));
        app.MapGet("/privacidade", () => Results.Text(Privacy, Html));

        await app.StartAsync(cancellationToken);
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new RecordingServer(app, paths, new Uri(address));
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
