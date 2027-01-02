using System.Net;
using System.Runtime.Versioning;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Juker.IntegrationTests.Package.Backblaze;

/// <summary>
/// Um serviço de fora, servido pelo próprio teste. Atende em dois lugares, os dois só desta máquina: em <c>127.0.0.1</c> e na ponte do
/// Docker, que é por onde um contêiner o alcança. As portas são as que estiverem livres.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class OutsideService : IAsyncDisposable
{
    private readonly WebApplication _app;

    private OutsideService(WebApplication app, Uri here, Uri fromContainer)
    {
        _app = app;
        Here = here;
        FromContainer = fromContainer;
    }

    /// <summary>O endereço para quem roda nesta máquina, sem a barra do fim.</summary>
    public Uri Here { get; }

    /// <summary>O endereço para quem roda num contêiner da rede comum do Docker.</summary>
    public Uri FromContainer { get; }

    public static async Task<OutsideService> StartAsync(RequestDelegate answer, CancellationToken cancellationToken)
    {
        var bridge = await BridgeAsync(cancellationToken);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Loopback, 0);
            kestrel.Listen(bridge, 0);
        });
        var app = builder.Build();
        app.Run(answer);
        await app.StartAsync(cancellationToken);
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Select(address => new Uri(address)).ToList();
        return new OutsideService(app, addresses.Single(address => address.IsLoopback), addresses.Single(address => !address.IsLoopback));
    }

    public async ValueTask DisposeAsync()
    {
        using var now = new CancellationTokenSource();
        await now.CancelAsync();
        await _app.StopAsync(now.Token);
        await _app.DisposeAsync();
    }

    private static async Task<IPAddress> BridgeAsync(CancellationToken cancellationToken)
    {
        var inspect = await ChildProcess.RunAsync(
            "docker", ["network", "inspect", "bridge", "--format", "{{(index .IPAM.Config 0).Gateway}}"], Path.GetTempPath(), cancellationToken);
        inspect.ExitCode.Should().Be(0, "o Docker diz qual é a ponte dele. Tela:\n{0}", inspect.Screen);
        return IPAddress.Parse(inspect.Output.Trim());
    }
}
