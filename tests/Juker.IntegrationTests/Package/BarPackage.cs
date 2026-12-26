using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using Juker.IntegrationTests.Tooling;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Um pacote que sobe de verdade no Docker desta máquina, só em <c>127.0.0.1</c>. Ao ser descartado, apaga o projeto dele no
/// Docker, com os volumes, e as etiquetas de imagem que criou. Nada além disso.
/// </summary>
internal sealed partial class BarPackage : IAsyncDisposable
{
    private const string Https = "https";
    private const string Http = "http";

    private static readonly TimeSpan OnAirTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan PollingInterval = TimeSpan.FromMilliseconds(500);

    private readonly HashSet<string> _tags = new(StringComparer.Ordinal);
    private readonly ServiceProvider _services;

    /// <param name="domain">O nome do site: <c>juker.internal</c> aqui, <c>localhost</c> para abrir no navegador.</param>
    public BarPackage(string domain)
    {
        Domain = domain;
        PublicUrl = $"https://{domain}:{Network.HttpsPort}";

        var services = new ServiceCollection();
        AddClient(services, Https, PublicUrl, Network.HttpsPort);
        AddClient(services, Http, $"http://{domain}:{Network.HttpPort}", Network.HttpPort);
        _services = services.BuildServiceProvider();
    }

    public string Domain { get; }

    public string PublicUrl { get; }

    public PackageNetwork Network { get; } = PackageNetwork.Next();

    public PackageFolder Folder { get; } = new();

    /// <summary>A imagem que o <c>.env</c> manda pôr no ar.</summary>
    public string? Image => Folder.Variable("JUKER_IMAGE") is { Length: > 0 } image ? image : null;

    /// <summary>Um cliente que chega por <c>127.0.0.1</c>, com o nome do site, e só confia no certificado do próprio Caddy.</summary>
    public HttpClient CreateClient() => _services.GetRequiredService<IHttpClientFactory>().CreateClient(Https);

    /// <summary>O mesmo, pela porta sem HTTPS.</summary>
    public HttpClient CreatePlainClient() => _services.GetRequiredService<IHttpClientFactory>().CreateClient(Http);

    /// <summary>Roda o <c>preparar.sh</c> e, se deu certo, põe no <c>.env</c> as portas e as sub-redes do teste.</summary>
    public async Task<ScriptResult> PrepareAsync(CancellationToken cancellationToken)
    {
        var result = await Folder.PrepareAsync(Domain, PackageFolder.Contact, cancellationToken);
        if (File.Exists(Folder.EnvFile))
        {
            UseTestNetwork();
        }

        return result;
    }

    /// <summary>As variáveis que a pessoa muda: endereço com a porta, portas só desta máquina e sub-redes próprias.</summary>
    public void UseTestNetwork()
    {
        Folder.SetVariable("JUKER_PUBLIC_URL", PublicUrl);
        Folder.SetVariable("JUKER_HTTP_PORT", $"127.0.0.1:{Network.HttpPort}");
        Folder.SetVariable("JUKER_HTTPS_PORT", $"127.0.0.1:{Network.HttpsPort}");
        Folder.SetVariable("JUKER_SUBNET_V4", Network.SubnetV4);
        Folder.SetVariable("JUKER_SUBNET_V6", Network.SubnetV6);
    }

    /// <summary>Monta a imagem deste repositório e a põe no ar.</summary>
    public async Task<ScriptResult> BuildAndUpdateAsync(CancellationToken cancellationToken)
    {
        var result = await Folder.RunAsync(
            "atualizar.sh",
            [],
            cancellationToken,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["JUKER_REPO"] = RepositoryPaths.Root });

        // A etiqueta é do script. Se ele falhou antes de gravá-la no .env, ela ainda aparece no que o dotnet publish escreveu.
        _tags.UnionWith(BuiltTag().Matches($"{result.Screen}\n{Image}").Select(match => match.Value));
        return result;
    }

    /// <summary>Uma etiqueta <c>juker:…</c> nova para uma imagem que já está nesta máquina.</summary>
    public async Task<string> TagAsync(string image, CancellationToken cancellationToken)
    {
        var tag = $"juker:teste-{PackageFolder.RandomLetters()}";
        _tags.Add(tag);
        await DockerAsync(["tag", image, tag], cancellationToken);
        return tag;
    }

    /// <summary>A imagem do Caddy que o <c>compose.yaml</c> fixa, baixada se ainda não está nesta máquina.</summary>
    public async Task<string> CaddyImageAsync(CancellationToken cancellationToken)
    {
        // O Compose não lê nada sem JUKER_IMAGE, que ainda pode faltar.
        var config = await Folder.ComposeAsync(
            ["config", "--format", "json"],
            cancellationToken,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["JUKER_IMAGE"] = "juker:nenhuma" });
        using var document = JsonDocument.Parse(Succeeded(config, "docker compose config").Output);
        var image = document.RootElement.GetProperty("services").GetProperty("caddy").GetProperty("image").GetString()!;

        var local = await ChildProcess.RunAsync("docker", ["image", "inspect", image], Folder.Elsewhere, cancellationToken);
        if (local.ExitCode != 0)
        {
            await DockerAsync(["pull", "--quiet", image], cancellationToken);
        }

        return image;
    }

    /// <summary>Roda um comando do Compose que faz parte da preparação: se ele falhar, o teste não tem como continuar.</summary>
    public async Task<string> ComposeAsync(CancellationToken cancellationToken, params string[] arguments) =>
        Succeeded(await Folder.ComposeAsync(arguments, cancellationToken), $"docker compose {string.Join(' ', arguments)}").Output;

    /// <summary>Roda SQL no banco do Juker e devolve as linhas, com as colunas separadas por <c>|</c>.</summary>
    public async Task<string[]> SqlAsync(string sql, CancellationToken cancellationToken)
    {
        var output = await ComposeAsync(
            cancellationToken, "exec", "-T", "postgres", "psql", "-X", "-q", "-A", "-t", "-v", "ON_ERROR_STOP=1", "-U", "juker", "-d", "juker", "-c", sql);
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>Um campo do <c>docker inspect</c> do contêiner do serviço, rodando ou não.</summary>
    public async Task<string> InspectAsync(string service, string format, CancellationToken cancellationToken)
    {
        var container = (await ComposeAsync(cancellationToken, "ps", "--all", "--quiet", service)).Trim();
        return (await DockerAsync(["inspect", "--format", format, container], cancellationToken)).Trim();
    }

    /// <summary>Muda quando o contêiner do serviço é trocado, parado ou reiniciado.</summary>
    public Task<string> RunOfAsync(string service, CancellationToken cancellationToken) =>
        InspectAsync(service, "{{.Id}} {{.State.StartedAt}} {{.RestartCount}} {{.State.Running}}", cancellationToken);

    /// <summary>O status da página inicial, esperando até ela abrir ou o prazo acabar.</summary>
    public async Task<HttpStatusCode?> HomeStatusAsync(CancellationToken cancellationToken, TimeSpan? within = null)
    {
        using var client = CreateClient();
        return await HealthPolling.WaitForStatusAsync(client, "/", HttpStatusCode.OK, within ?? OnAirTimeout, cancellationToken);
    }

    /// <summary>Espera a condição ou o prazo. Devolve se ela aconteceu.</summary>
    public static async Task<bool> WaitUntilAsync(
        Func<Task<bool>> condition, TimeSpan timeout, CancellationToken cancellationToken, TimeSpan? every = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        using var timer = new PeriodicTimer(every ?? PollingInterval);
        try
        {
            do
            {
                if (await condition())
                {
                    return true;
                }
            }
            while (await timer.WaitForNextTickAsync(deadline.Token));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // prazo esgotado
        }

        return false;
    }

    /// <summary>O valor de um cabeçalho da resposta, ou vazio se ele não veio.</summary>
    public static string HeaderOf(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : "";

    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        try
        {
            await RemoveFromDockerAsync();
        }
        finally
        {
            Folder.Dispose();
        }
    }

    // Só pelo nome do projeto e de uma pasta vazia: a limpeza funciona mesmo com o .env ou o compose.yaml estragados. Não usa o
    // cancelamento do teste, que pode ter estourado o prazo.
    private async Task RemoveFromDockerAsync()
    {
        var failures = new List<string>();
        var down = await ChildProcess.RunAsync(
            "docker",
            ["compose", "--project-name", Folder.Project, "down", "--volumes", "--remove-orphans", "--timeout", "10"],
            Folder.Elsewhere,
            CancellationToken.None);
        if (down.ExitCode != 0)
        {
            failures.Add(down.Screen);
        }

        foreach (var tag in _tags)
        {
            var exists = await ChildProcess.RunAsync("docker", ["image", "inspect", tag], Folder.Elsewhere, CancellationToken.None);
            if (exists.ExitCode != 0)
            {
                continue;
            }

            var remove = await ChildProcess.RunAsync("docker", ["image", "rm", tag], Folder.Elsewhere, CancellationToken.None);
            if (remove.ExitCode != 0)
            {
                failures.Add(remove.Screen);
            }
        }

        string[][] listings = [["ps", "--all"], ["volume", "ls"], ["network", "ls"]];
        foreach (var listing in listings)
        {
            var left = await ChildProcess.RunAsync(
                "docker",
                [.. listing, "--quiet", "--filter", $"label=com.docker.compose.project={Folder.Project}"],
                Folder.Elsewhere,
                CancellationToken.None);
            if (left.ExitCode != 0 || left.Output.Trim().Length > 0)
            {
                failures.Add($"docker {string.Join(' ', listing)}: {left.Screen}");
            }
        }

        if (failures.Count > 0)
        {
            throw new InvalidOperationException($"Sobrou coisa do {Folder.Project} no Docker:\n{string.Join('\n', failures)}");
        }
    }

    private async Task<string> DockerAsync(string[] arguments, CancellationToken cancellationToken) => Succeeded(
        await ChildProcess.RunAsync("docker", arguments, Folder.Elsewhere, cancellationToken), $"docker {string.Join(' ', arguments)}").Output;

    private static ScriptResult Succeeded(ScriptResult result, string command) => result.ExitCode == 0
        ? result
        : throw new InvalidOperationException($"{command} terminou com {result.ExitCode}:\n{result.Screen}");

    private static void AddClient(ServiceCollection services, string name, string address, int port) => services
        .AddHttpClient(name, client =>
        {
            client.BaseAddress = new Uri(address);
            client.Timeout = TimeSpan.FromSeconds(30);
        })
        .ConfigurePrimaryHttpMessageHandler(() => Handler(port));

    private static SocketsHttpHandler Handler(int port)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            ConnectCallback = async (_, cancellationToken) =>
            {
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(IPAddress.Loopback, port, cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };
        handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, _) =>
            certificate?.Issuer.Contains("Caddy Local Authority", StringComparison.Ordinal) == true;
        return handler;
    }

    [GeneratedRegex(@"\bjuker:\d{8}-\d{6}\b", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BuiltTag();
}
