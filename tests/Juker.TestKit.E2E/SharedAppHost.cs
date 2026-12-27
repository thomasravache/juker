using System.Net;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Juker.TestKit.E2E.FakeVideoApi;

namespace Juker.TestKit.E2E;

/// <summary>
/// O AppHost compartilhado pelas instâncias do <see cref="AspireAppFixture"/> no processo de teste: uma subida por
/// execução, com o relógio do servidor levado às 20:00 de São Paulo. O <see cref="AppHostShutdown"/> o desliga no fim.
/// </summary>
internal sealed class SharedAppHost : IAsyncDisposable
{
    private const string HostResource = "juker-host";
    private const string HttpEndpoint = "http";
    private const string EnvironmentVariable = "ASPNETCORE_ENVIRONMENT";
    private const string E2EEnvironment = "E2E";
    private const string ReadyPath = "/health/ready";
    private const string TelemetryEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";

    // Prazo da subida (primeira execução pode baixar a imagem do Postgres); a meta com imagens em cache é < 60 s.
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(5);

    // Parar leva uns 3 s e subir, uns 5 s: isto é só contra impasse.
    private static readonly TimeSpan RestartTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan ReadyPollInterval = TimeSpan.FromMilliseconds(250);

    private readonly DistributedApplication _app;
    private readonly FakeVideoApiServer _videos;

    // Uma soma só para a execução: cada classe tem o próprio TestControlClient, e o relógio do host é o mesmo.
    private readonly AdvancedTime _advanced = new();

    private SharedAppHost(DistributedApplication app, FakeVideoApiServer videos, Uri hostUrl)
    {
        _app = app;
        _videos = videos;
        HostUrl = hostUrl;
    }

    /// <summary>O AppHost desta execução.</summary>
    public static OncePerRun<SharedAppHost> Run { get; } = new(StartAsync);

    public Uri HostUrl { get; }

    /// <summary>Se a cota do dia acabou no YouTube falso (SPEC-0038).</summary>
    public bool IsVideoQuotaOver
    {
        get => _videos.IsQuotaOver;
        set => _videos.IsQuotaOver = value;
    }

    /// <summary>Um cliente HTTP do host (pela fábrica do Aspire).</summary>
    public HttpClient CreateHostClient() => _app.CreateHttpClient(HostResource, HttpEndpoint);

    /// <summary>O controle de teste do host, com a soma do que toda a execução já adiantou.</summary>
    public TestControlClient CreateControl(HttpClient http) => new(http, _advanced);

    /// <summary>Para o processo do host e volta quando ele acabou. O Postgres continua no ar.</summary>
    public async Task StopHostAsync()
    {
        using var timeout = new CancellationTokenSource(RestartTimeout);
        await ExecuteAsync(KnownResourceCommands.StopCommand, timeout.Token);
        await _app.ResourceNotifications.WaitForResourceAsync(HostResource, KnownResourceStates.TerminalStates, timeout.Token);
    }

    /// <summary>Sobe o host de novo no mesmo endereço, e só volta com ele pronto e na hora de teste.</summary>
    public async Task StartHostAsync()
    {
        using var timeout = new CancellationTokenSource(RestartTimeout);
        try
        {
            await ExecuteAsync(KnownResourceCommands.StartCommand, timeout.Token);
            await _app.ResourceNotifications.WaitForResourceAsync(HostResource, KnownResourceStates.Running, timeout.Token);
            await WaitUntilReadyAsync(_app, timeout.Token);
            using var client = CreateHostClient();
            await CreateControl(client).RestoreClockAsync();
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(
                $"O {HostResource} não voltou depois de parado: {error.Message} As outras classes desta execução usam o mesmo host e "
                + "vão falhar por causa disto, e não por defeito delas.",
                error);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        await _videos.DisposeAsync();
    }

    private static async Task<SharedAppHost> StartAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(StartupTimeout);

        // Antes do host, que recebe o endereço dela; depois de um reinício, ela continua no mesmo lugar.
        var videos = await FakeVideoApiServer.StartAsync(timeout.Token);
        try
        {
            return await StartAsync(videos, timeout.Token);
        }
        catch
        {
            await videos.DisposeAsync();
            throw;
        }
    }

    private static async Task<SharedAppHost> StartAsync(FakeVideoApiServer videos, CancellationToken cancellationToken)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Juker_AppHost>(cancellationToken);

        // O host roda no ambiente E2E (relógio controlável e /_test/*), acima do perfil de inicialização do projeto.
        builder.CreateResourceBuilder<ProjectResource>(HostResource)
            .WithEnvironment(EnvironmentVariable, E2EEnvironment)
            .WithEnvironment("YouTube__ApiKey", FakeVideoApiServer.Key)
            .WithEnvironment("YouTube__BaseUrl", videos.BaseUrl.AbsoluteUri)

            // Ninguém recebe a telemetria no teste, e o host passaria uns 15 s tentando mandá-la antes de sair: mais do que o Aspire espera.
            .WithEnvironment(context => context.EnvironmentVariables.Remove(TelemetryEndpointVariable));

        var app = await builder.BuildAsync(cancellationToken);
        try
        {
            await app.StartAsync(cancellationToken);
            await app.ResourceNotifications.WaitForResourceAsync(HostResource, KnownResourceStates.Running, cancellationToken);
            await WaitUntilReadyAsync(app, cancellationToken);
            var shared = new SharedAppHost(app, videos, app.GetEndpoint(HostResource, HttpEndpoint));
            await shared.AdvanceToNightAsync();
            return shared;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }

    // Uma vez por subida, e não por classe: cada chamada somaria mais um avanço ao relógio, que é um só (SPEC-0031).
    private async Task AdvanceToNightAsync()
    {
        using var client = CreateHostClient();
        await NightClock.AdvanceToNightAsync(CreateControl(client), TimeProvider.System);
    }

    private async Task ExecuteAsync(string command, CancellationToken cancellationToken)
    {
        var result = await _app.ResourceCommands.ExecuteCommandAsync(HostResource, command, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException($"O Aspire não executou “{command}” no {HostResource}: {result.Message}");
        }
    }

    /// <summary>Espera por condição (ADR-0013, regra 9): <c>/health/ready</c> = 200 a cada tique, até o prazo.</summary>
    private static async Task WaitUntilReadyAsync(DistributedApplication app, CancellationToken cancellationToken)
    {
        using var client = app.CreateHttpClient(HostResource, HttpEndpoint);
        using var timer = new PeriodicTimer(ReadyPollInterval);
        HttpStatusCode? last = null;
        do
        {
            try
            {
                using var response = await client.GetAsync(new Uri(ReadyPath, UriKind.Relative), cancellationToken);
                last = response.StatusCode;
                if (last == HttpStatusCode.OK)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // o host ainda não aceita conexões: tenta de novo no próximo tique
            }
        }
        while (await WaitForNextTickAsync(timer, cancellationToken));

        throw new TimeoutException($"O host não ficou pronto em {ReadyPath} (último status: {last?.ToString() ?? "sem resposta"}).");
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
