using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O servidor com dois sites, montado uma vez para a classe, pelo caminho da pessoa: o <c>preparar-servidor.sh</c> num Ubuntu de
/// mentira cria as pastas, que vêm para cá; as redes dele são criadas no Docker desta máquina com outro nome; e o
/// <c>preparar.sh servidor</c> e o <c>atualizar.sh</c> põem o Juker no ar. Monta no primeiro teste, para a falha sair como asserção.
/// </summary>
[UnsupportedOSPlatform("windows")]
public sealed partial class SharedEntry : IAsyncLifetime
{
    internal const string JukerSite = "juker.internal";
    internal const string SampleSite = "exemplo.internal";
    internal const string SamplePage = "pagina do exemplo";
    internal const string BackupSecret = "segredo-da-copia";
    internal const string SampleSecret = "segredo-do-exemplo";

    private const string Yes = "PREPARAR\n";

    // Uma página só, sem nada do Juker.
    private const string SampleCompose = $$"""
        services:
          exemplo:
            image: CADDY
            command: ["caddy", "respond", "--listen", ":8080", "{{SamplePage}}"]
            networks: [entrada]
        networks:
          entrada:
            name: PREFIXO-entrada-exemplo
            external: true
        """;

    // O miolo do site do outro app vem do repositório dele: aqui, o mínimo.
    private const string SampleCaddyfile = $$"""
        {{SampleSite}} {
        	log exemplo {
        		output file /registros/exemplo/acesso.log
        	}
        	reverse_proxy exemplo:8080
        }
        """;

    // O que muda na entrada só por causa do teste: portas livres, só desta máquina; as redes dos celulares; e o poder de ler arquivos
    // de outro dono, porque aqui a pasta é de quem roda o teste, e no servidor é do root.
    private const string EntryOverride = """
        services:
          caddy:
            cap_add: [DAC_OVERRIDE]
            ports: !override
              - "127.0.0.1:HTTP:80"
              - "127.0.0.1:TLS:443"
            networks:
              celular-a:
              celular-b:
        networks:
          celular-a:
            name: PREFIXO-celular-a
            external: true
          celular-b:
            name: PREFIXO-celular-b
            external: true
        """;

    // Troca o nome das redes que o script cita pelos do teste. O resto vai como veio.
    private const string DockerWithTestNetworks = """
        #!/usr/bin/env bash
        argumentos=()
        for argumento in "$@"; do
          [[ "$argumento" == *PREFIXO-entrada-* ]] || argumento="${argumento//entrada-juker/PREFIXO-entrada-juker}"
          argumentos+=("$argumento")
        done
        exec DOCKER "${argumentos[@]}"
        """;

    // Na ordem em que o Compose os lê sozinho, com o do teste no fim.
    private static readonly string[] EntryComposeFiles = ["compose.yaml", "compose.override.yaml", "teste.yaml"];

    private static readonly TimeSpan OnAirTimeout = TimeSpan.FromSeconds(60);

    private readonly string _root = Directory.CreateTempSubdirectory("juker-entrada-").FullName;
    private readonly string _id = $"juker-teste-{PackageFolder.RandomLetters()}";
    private readonly List<string> _networks = [];
    private readonly List<Phone> _phones = [];
    private readonly HashSet<string> _tags = new(StringComparer.Ordinal);
    private Task? _setup;
    private string _caddy = "";

    internal string Juker => Path.Combine(_root, "apps", "juker");

    internal string Entry => Path.Combine(_root, "apps", "entrada");

    internal string Sample => Path.Combine(_root, "apps", "exemplo");

    internal Phone PhoneA => _phones[0];

    internal Phone PhoneB => _phones[1];

    /// <summary>As linhas do <c>.env</c> do jeito que o <c>preparar.sh servidor</c> o deixou.</summary>
    internal string[] PreparedEnv { get; private set; } = [];

    internal UnixFileMode PreparedEnvMode { get; private set; }

    /// <summary>As duas sub-redes da rede entre a entrada e o Juker.</summary>
    internal PackageNetwork JukerNetwork { get; } = PackageNetwork.Next();

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Os dois sites no ar, como todo teste começa, mesmo que o anterior tenha parado o Juker.</summary>
    internal async Task OnAirAsync(CancellationToken cancellationToken)
    {
        await (_setup ??= SetUpAsync());
        await ComposeAsync(Juker, cancellationToken, "up", "--detach");
        await ShouldOpenAsync(cancellationToken);
    }

    /// <summary>Espera o site do Juker abrir pela entrada.</summary>
    internal async Task ShouldOpenAsync(CancellationToken cancellationToken)
    {
        (int Status, string Screen) last = default;
        var open = await BarPackage.WaitUntilAsync(
            async () => (last = await GetAsync(PhoneA, PhoneA.V4, $"https://{JukerSite}/", cancellationToken)).Status == 200, OnAirTimeout, cancellationToken);
        open.Should().BeTrue("o site do Juker abre pela entrada. O último pedido mostrou:\n{0}", last.Screen);
    }

    /// <summary>
    /// Pede um endereço de um celular. O <paramref name="from"/>, um dos endereços dele, diz se o pedido vai por IPv4 ou por IPv6.
    /// Com <paramref name="form"/>, manda um formulário.
    /// </summary>
    internal async Task<(int Status, string Screen)> GetAsync(
        Phone phone, string from, string url, CancellationToken cancellationToken, string? form = null, string? forwardedFor = null)
    {
        var entry = await AddressesAsync($"{_id}-entrada", "caddy", cancellationToken);
        var network = from[..(from.LastIndexOfAny(['.', ':']) + 1)];
        var server = entry.Single(address => address.StartsWith(network, StringComparison.Ordinal));
        List<string> wget = ["wget", "-S", "-T", "15", "--no-check-certificate", "-O", "-"];
        if (forwardedFor is not null)
        {
            wget.AddRange(["--header", $"X-Forwarded-For: {forwardedFor}"]);
        }

        if (form is not null)
        {
            wget.AddRange(["--post-data", form]);
        }

        var result = await DockerAsync(
            ["exec", phone.Container, "sh", "-c", "echo \"$1 $2 $3\" > /etc/hosts; shift 3; exec \"$@\"", "sh", server, JukerSite, SampleSite, .. wget, url],
            cancellationToken);
        var status = Status().Match(result.Error);
        return (status.Success ? int.Parse(status.Groups["code"].Value, CultureInfo.InvariantCulture) : 0, result.Screen);
    }

    /// <summary>Roda um comando num contêiner, com o código de saída que ele der.</summary>
    internal static Task<ScriptResult> ExecAsync(string folder, string service, string command, CancellationToken cancellationToken) =>
        RunAsync("docker", ["compose", "exec", "-T", service, "sh", "-c", command], folder, cancellationToken);

    /// <summary>Um comando do Compose na pasta de um app ou da entrada, como a pessoa o rodaria.</summary>
    internal static async Task<string> ComposeAsync(string folder, CancellationToken cancellationToken, params string[] arguments) =>
        Succeeded(await RunAsync("docker", ["compose", .. arguments], folder, cancellationToken), string.Join(' ', arguments)).Output;

    /// <summary>Um campo do <c>docker inspect</c> do contêiner de um serviço.</summary>
    internal async Task<string> InspectAsync(string folder, string service, string format, CancellationToken cancellationToken)
    {
        var container = (await ComposeAsync(folder, cancellationToken, "ps", "--all", "--quiet", service)).Trim();
        return Succeeded(await DockerAsync(["inspect", "--format", format, container], cancellationToken), "inspect").Output.Trim();
    }

    /// <summary>Todos os endereços de um serviço do Juker, em todas as redes dele.</summary>
    internal Task<string[]> JukerAddressesAsync(string service, CancellationToken cancellationToken) =>
        AddressesAsync($"{_id}-juker", service, cancellationToken);

    /// <summary>Todos os endereços da entrada.</summary>
    internal Task<string[]> EntryAddressesAsync(CancellationToken cancellationToken) => AddressesAsync($"{_id}-entrada", "caddy", cancellationToken);

    public async ValueTask DisposeAsync()
    {
        var failures = new List<string>();
        foreach (var project in (string[])["juker", "exemplo", "entrada"])
        {
            await RemoveAsync(["compose", "--project-name", $"{_id}-{project}", "down", "--volumes", "--remove-orphans", "--timeout", "5"]);
        }

        foreach (var phone in _phones)
        {
            await RemoveAsync(["rm", "--force", "--volumes", phone.Container]);
        }

        foreach (var network in _networks)
        {
            await RemoveAsync(["network", "rm", network]);
        }

        foreach (var tag in _tags)
        {
            await RemoveAsync(["image", "rm", tag]);
        }

        Directory.Delete(_root, recursive: true);
        if (failures.Count > 0)
        {
            throw new InvalidOperationException($"Sobrou coisa do {_id} no Docker:\n{string.Join('\n', failures)}");
        }

        async Task RemoveAsync(string[] arguments)
        {
            var result = await DockerAsync(arguments, CancellationToken.None);
            if (result.ExitCode != 0)
            {
                failures.Add(result.Screen);
            }
        }
    }

    private async Task SetUpAsync()
    {
        File.Exists(RepositoryPaths.Combine("deploy", "servidor", "preparar-servidor.sh"))
            .Should().BeTrue("quem cria as pastas e a rede é o deploy/servidor/preparar-servidor.sh");

        await CreateFoldersAsync();
        await CreateNetworksAsync();
        await StartEntryAsync();
        await StartSampleAsync();
        await PrepareJukerAsync();
        await StartJukerAsync();
    }

    // As pastas como o preparar-servidor.sh as deixa, para o Juker e para o app de exemplo.
    private async Task CreateFoldersAsync()
    {
        await using var server = await UbuntuServer.StartAsync("limpo", CancellationToken.None);
        foreach (var app in (string[])["juker", "exemplo"])
        {
            var prepared = await server.RunAsync($"/codigo/deploy/servidor/preparar-servidor.sh {app}", CancellationToken.None, Yes);
            prepared.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", prepared.Screen);
            (await server.ShellAsync($"cat /falso/estado/redes/entrada-{app}", CancellationToken.None))
                .Should().StartWith("nao|sim|", "a rede entre a entrada e o app não sai para a internet e tem IPv6");
        }

        await server.CopyAsync("/srv/apps", Path.Combine(_root, "apps"), CancellationToken.None);
        foreach (var file in Directory.EnumerateFiles(_root, "*.yaml", SearchOption.AllDirectories))
        {
            var text = await File.ReadAllTextAsync(file);
            await File.WriteAllTextAsync(file, NetworkName().Replace(text, $"{_id}-$0"));
        }
    }

    private async Task CreateNetworksAsync()
    {
        await CreateNetworkAsync("entrada-juker", JukerNetwork, "--internal");
        await CreateNetworkAsync("entrada-exemplo", PackageNetwork.Next(), "--internal");
        await CreateNetworkAsync("celular-a", PackageNetwork.Next());
        await CreateNetworkAsync("celular-b", PackageNetwork.Next());

        async Task CreateNetworkAsync(string name, PackageNetwork network, params string[] options)
        {
            var created = await DockerAsync(
                ["network", "create", .. options, "--ipv6", "--subnet", network.SubnetV4, "--subnet", network.SubnetV6, $"{_id}-{name}"],
                CancellationToken.None);
            Succeeded(created, $"network create {name}");
            _networks.Add($"{_id}-{name}");
        }
    }

    // A entrada sobe antes de qualquer site existir.
    private async Task StartEntryAsync()
    {
        var ports = PackageNetwork.Next();
        await File.WriteAllTextAsync(
            Path.Combine(Entry, "teste.yaml"),
            EntryOverride.Replace("HTTP", Number(ports.HttpPort), StringComparison.Ordinal)
                .Replace("TLS", Number(ports.HttpsPort), StringComparison.Ordinal)
                .Replace("PREFIXO", _id, StringComparison.Ordinal));
        // Com o caminho inteiro, vale também para quem chama o Compose de outra pasta
        var files = EntryComposeFiles.Select(file => Path.Combine(Entry, file)).Where(File.Exists);
        await File.AppendAllLinesAsync(
            Path.Combine(Entry, ".env"), [$"COMPOSE_PROJECT_NAME={_id}-entrada", $"COMPOSE_FILE={string.Join(':', files)}"]);

        await ComposeAsync(Entry, CancellationToken.None, "up", "--detach");
        (await InspectAsync(Entry, "caddy", "{{.State.Running}} {{.RestartCount}}", CancellationToken.None))
            .Should().Be("true 0", "a entrada sobe sem nenhum site");
        _caddy = await InspectAsync(Entry, "caddy", "{{.Config.Image}}", CancellationToken.None);

        foreach (var name in (string[])["celular-a", "celular-b"])
        {
            var container = $"{_id}-{name}-1";
            var started = await DockerAsync(
                ["run", "--detach", "--init", "--name", container, "--network", $"{_id}-{name}", _caddy, "sleep", "infinity"], CancellationToken.None);
            Succeeded(started, $"run {name}");
            var addresses = Succeeded(
                await DockerAsync(
                    ["inspect", "--format", "{{range .NetworkSettings.Networks}}{{.IPAddress}} {{.GlobalIPv6Address}}{{end}}", container], CancellationToken.None),
                "inspect").Output.Trim().Split(' ');
            _phones.Add(new Phone(container, addresses[0], addresses[1]));
        }
    }

    private async Task StartSampleAsync()
    {
        await File.WriteAllTextAsync(
            Path.Combine(Sample, "compose.yaml"),
            SampleCompose.Replace("CADDY", _caddy, StringComparison.Ordinal).Replace("PREFIXO", _id, StringComparison.Ordinal));
        await File.WriteAllLinesAsync(Path.Combine(Sample, ".env"), [$"COMPOSE_PROJECT_NAME={_id}-exemplo", $"SENHA={SampleSecret}"]);
        await ComposeAsync(Sample, CancellationToken.None, "up", "--detach");

        // O site dele entra no ar quando o preparar.sh do Juker recarregar a entrada
        await File.WriteAllTextAsync(Path.Combine(Entry, "sites", "exemplo.caddy"), SampleCaddyfile);
    }

    private async Task PrepareJukerAsync()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "comandos")).FullName;
        var docker = Path.Combine(folder, "docker");
        await File.WriteAllTextAsync(
            docker,
            DockerWithTestNetworks.Replace("PREFIXO", _id, StringComparison.Ordinal)
                .Replace("DOCKER", UbuntuServer.DockerProgram(), StringComparison.Ordinal));
        File.SetUnixFileMode(docker, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        // O preparar.sh copia para o .env as linhas do exemplo que não são dele
        await File.AppendAllLinesAsync(Path.Combine(Juker, ".env.exemplo"), [$"COMPOSE_PROJECT_NAME={_id}-juker"]);
        var prepared = await ChildProcess.RunAsync(
            Path.Combine(Juker, "preparar.sh"),
            ["servidor"],
            _root,
            CancellationToken.None,
            Encoding.UTF8.GetBytes($"{JukerSite}\n{PackageFolder.Contact}\n"),
            new Dictionary<string, string>(StringComparer.Ordinal) { ["PATH"] = $"{folder}:{Environment.GetEnvironmentVariable("PATH")}" });
        prepared.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", prepared.Screen);

        var env = Path.Combine(Juker, ".env");
        PreparedEnv = await File.ReadAllLinesAsync(env);
        PreparedEnvMode = File.GetUnixFileMode(env);
    }

    private async Task StartJukerAsync()
    {
        // As portas e a rede do pacote são as do teste. O que é da entrada fica como o script escreveu
        var network = PackageNetwork.Next();
        string[] changed =
        [
            $"JUKER_HTTP_PORT=127.0.0.1:{network.HttpPort}", $"JUKER_HTTPS_PORT=127.0.0.1:{network.HttpsPort}",
            $"JUKER_SUBNET_V4={network.SubnetV4}", $"JUKER_SUBNET_V6={network.SubnetV6}",
        ];
        var names = changed.Select(line => line[..(line.IndexOf('=', StringComparison.Ordinal) + 1)]).ToList();
        await File.WriteAllLinesAsync(
            Path.Combine(Juker, ".env"),
            [.. PreparedEnv.Where(line => !names.Any(name => line.StartsWith(name, StringComparison.Ordinal))), .. changed]);
        Directory.CreateDirectory(Path.Combine(Juker, "copias"));
        await File.WriteAllTextAsync(Path.Combine(Juker, "copias", "prova.dump"), BackupSecret);

        var update = await ChildProcess.RunAsync(
            Path.Combine(Juker, "atualizar.sh"),
            [],
            _root,
            CancellationToken.None,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["JUKER_REPO"] = RepositoryPaths.Root });

        // Só a etiqueta que o script criou: o .env também cita uma nos comentários, como exemplo
        var image = (await File.ReadAllLinesAsync(Path.Combine(Juker, ".env"))).Last(line => line.StartsWith("JUKER_IMAGE=", StringComparison.Ordinal));
        _tags.UnionWith(BuiltTag().Matches($"{update.Screen}\n{image}").Select(match => match.Value));
        update.ExitCode.Should().Be(0, "o atualizar.sh precisa pôr o pacote no ar. Tela:\n{0}", update.Screen);
    }

    private async Task<string[]> AddressesAsync(string project, string service, CancellationToken cancellationToken)
    {
        var listing = await DockerAsync(
            ["ps", "--quiet", "--filter", $"label=com.docker.compose.project={project}", "--filter", $"label=com.docker.compose.service={service}"],
            cancellationToken);
        var container = Succeeded(listing, "ps").Output.Trim();
        var inspect = await DockerAsync(
            ["inspect", "--format", "{{range .NetworkSettings.Networks}}{{.IPAddress}} {{.GlobalIPv6Address}} {{end}}", container], cancellationToken);
        return Succeeded(inspect, $"inspect {service}").Output.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private Task<ScriptResult> DockerAsync(string[] arguments, CancellationToken cancellationToken) => RunAsync("docker", arguments, _root, cancellationToken);

    private static Task<ScriptResult> RunAsync(string program, string[] arguments, string folder, CancellationToken cancellationToken) =>
        ChildProcess.RunAsync(program, arguments, folder, cancellationToken);

    private static ScriptResult Succeeded(ScriptResult result, string command) => result.ExitCode == 0
        ? result
        : throw new InvalidOperationException($"{command} terminou com {result.ExitCode}:\n{result.Screen}");

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\bentrada-(juker|exemplo)\b", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NetworkName();

    [GeneratedRegex(@"HTTP/1\.1 (?<code>\d{3})", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Status();

    [GeneratedRegex(@"\bjuker:\d{8}-\d{6}\b", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BuiltTag();
}
