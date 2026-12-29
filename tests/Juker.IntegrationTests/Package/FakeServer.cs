using System.Runtime.Versioning;
using System.Text;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O servidor do bar numa pasta desta máquina, alcançado por um <c>ssh</c> falso na frente do <c>PATH</c>. Ele anota o destino e o
/// comando, troca <c>/opt/juker/deploy</c> pela pasta e roda o comando aqui, só com as variáveis que o servidor teria. O
/// <c>docker</c> do servidor também anota as chamadas, mas é o de verdade. Nada sai desta máquina: o destino usa um nome que
/// nunca existe, e a pasta pessoal de quem roda o script é temporária.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class FakeServer : IDisposable
{
    public const string Destination = "juker@servidor.invalid";

    // Como o ssh de verdade, junta os argumentos num comando só. No corte, passa metade da imagem, que entra no docker load, ou da
    // cópia, a única resposta grande. No corte dos arquivos, passa metade de tudo o que é mandado.
    private const string FakeSsh = """
        #!/usr/bin/env bash
        source "$0.servidor"
        destino=""
        while (($#)); do
          case "$1" in
            -[BbcDEeFIiJLlmOopQRSWw]) shift 2 || exit 255 ;;
            --) shift; [[ -z "$destino" ]] || break ;;
            -*) shift ;;
            *) [[ -z "$destino" ]] || break; destino="$1"; shift ;;
          esac
        done
        comando="$*"
        printf '%s|%q\n' "$destino" "$comando" >> "$0.chamadas"
        modo="$(< "$0.modo")"
        if [[ "$modo" == Refused ]]; then
          echo "ssh: connect to host servidor.invalid port 22: Connection refused" >&2
          exit 255
        fi
        [[ -n "$comando" ]] || exit 0

        no_servidor() {
          cd "$casa" && env -i HOME="$casa" PATH="$programas:$PATH" LANG=C.UTF-8 COMPOSE_PROJECT_NAME="$projeto" \
            ${DOCKER_HOST:+DOCKER_HOST="$DOCKER_HOST"} ${DOCKER_CONFIG:+DOCKER_CONFIG="$DOCKER_CONFIG"} \
            bash -c "${comando//\/opt\/juker\/deploy/"$pasta"}"
        }
        if [[ "$modo" == Normal ]]; then
          no_servidor
          exit
        fi

        tudo="$(mktemp "$casa/.corte-XXXXXX")"
        trap 'rm -f -- "$tudo"' EXIT
        if [[ "$modo" == CutFiles || "$comando" == *"docker load"* ]]; then
          cat > "$tudo"
          head -c "$(($(stat -c %s "$tudo") / 2))" "$tudo" | no_servidor
          exit
        fi
        no_servidor > "$tudo"
        codigo=$?
        tamanho="$(stat -c %s "$tudo")"
        ((tamanho < 100000)) || tamanho=$((tamanho / 2))
        head -c "$tamanho" "$tudo"
        exit "$codigo"

        """;

    // O scp e o sftp chamam o ssh pelo caminho inteiro e passariam por fora do falso.
    private const string Blocked = """
        #!/usr/bin/env bash
        echo "Neste teste só o ssh chega ao servidor." >&2
        exit 255

        """;

    private const string DockerWithEveryImage = """
        #!/usr/bin/env bash
        exit 0

        """;

    private const string RecordingDocker = """
        #!/usr/bin/env bash
        printf '%s\n' "$*" >> "$0.chamadas"
        [[ "$1" != compose || ! -e "$0.sem-compose" ]] || exit 1
        export PATH="${PATH#*:}"
        exec docker "$@"

        """;

    private readonly string _root = Directory.CreateTempSubdirectory("juker-servidor-").FullName;
    private readonly string _bin;
    private readonly string _ssh;
    private readonly string _docker;

    /// <param name="package">O pacote que está no servidor. Sem ele, a pasta nasce vazia e lá nada sobe: o Compose falha.</param>
    public FakeServer(PackageFolder? package = null)
    {
        Deploy = package?.Deploy ?? Folder("servidor", "deploy");
        MachineHome = Folder("casa-desta-maquina");
        Home = Folder("servidor", "casa");
        _bin = Folder("bin");
        var serverBin = Folder("servidor", "bin");
        _ssh = Executable(_bin, "ssh", FakeSsh);
        Executable(_bin, "scp", Blocked);
        Executable(_bin, "sftp", Blocked);
        _docker = Executable(serverBin, "docker", RecordingDocker);
        if (package is null)
        {
            File.WriteAllText($"{_docker}.sem-compose", "");
        }

        File.WriteAllLines(
            $"{_ssh}.servidor",
            [$"pasta='{Deploy}'", $"casa='{Home}'", $"programas='{serverBin}'", $"projeto='{package?.Project}'"]);
        Connection = ConnectionMode.Normal;
    }

    /// <summary>A pasta que faz o papel de <c>/opt/juker/deploy</c>.</summary>
    public string Deploy { get; }

    public string EnvFile => Path.Combine(Deploy, ".env");

    /// <summary>A pasta pessoal de quem roda os scripts nesta máquina.</summary>
    public string MachineHome { get; }

    /// <summary>A pasta pessoal do <c>juker</c> no servidor, onde os comandos do <c>ssh</c> começam.</summary>
    public string Home { get; }

    public ConnectionMode Connection
    {
        set => File.WriteAllText($"{_ssh}.modo", value.ToString());
    }

    /// <summary>O destino de cada chamada ao <c>ssh</c>.</summary>
    public string[] Destinations => [.. Lines($"{_ssh}.chamadas").Select(call => call.Split('|')[0])];

    /// <summary>O que o servidor pediu ao <c>docker</c> dele, na ordem.</summary>
    public string[] DockerCalls => Lines($"{_docker}.chamadas");

    /// <summary>
    /// O <c>docker</c> desta máquina passa a dizer que tem qualquer imagem, até a de nome impossível: assim, quem recusa é o script.
    /// </summary>
    public void PretendEveryImageIsHere() => Executable(_bin, "docker", DockerWithEveryImage);

    /// <summary>Roda, a partir do pacote desta máquina, um script de <c>servidor/</c>.</summary>
    public async Task<ScriptResult> RunAsync(
        PackageFolder machine, string script, IEnumerable<string> arguments, CancellationToken cancellationToken, string answers = "")
    {
        await EnsureFakeAsync(cancellationToken);
        return await machine.RunAsync($"servidor/{script}", arguments, cancellationToken, answers, environment: Variables());
    }

    /// <summary>O mesmo, num terminal: é só nele que o Bash mostra a pergunta. O que ele mostra vem todo em <c>Output</c>.</summary>
    public async Task<ScriptResult> RunInTerminalAsync(
        PackageFolder machine, string script, IEnumerable<string> arguments, string answers, CancellationToken cancellationToken)
    {
        await EnsureFakeAsync(cancellationToken);
        var command = string.Join(' ', arguments.Prepend(Path.Combine(machine.Deploy, "servidor", script)).Select(part => $"'{part}'"));
        return await ChildProcess.RunAsync(
            "script", ["-qec", command, "/dev/null"], machine.Elsewhere, cancellationToken, Encoding.UTF8.GetBytes(answers), Variables());
    }

    /// <summary>Os arquivos da pasta do servidor, com o caminho a partir dela.</summary>
    public string[] Files() => FilesOf(Deploy);

    public static string[] FilesOf(string folder) =>
    [
        .. Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file))
            .Order(StringComparer.Ordinal),
    ];

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private Dictionary<string, string> Variables()
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = MachineHome,
            ["PATH"] = $"{Path.GetDirectoryName(_ssh)}:{Environment.GetEnvironmentVariable("PATH")}",
        };

        // Com outra pasta pessoal, o docker perderia a configuração de quem roda os testes.
        var docker = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".docker");
        if (Environment.GetEnvironmentVariable("DOCKER_CONFIG") is null && Directory.Exists(docker))
        {
            variables["DOCKER_CONFIG"] = docker;
        }

        return variables;
    }

    private async Task EnsureFakeAsync(CancellationToken cancellationToken)
    {
        var found = await ChildProcess.RunAsync("bash", ["-c", "command -v ssh"], _root, cancellationToken, environment: Variables());
        if (!string.Equals(found.Output.Trim(), _ssh, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"O ssh do teste precisa ser o falso, e é {found.Output}");
        }
    }

    private string Folder(params string[] parts) => Directory.CreateDirectory(Path.Combine([_root, .. parts])).FullName;

    private static string[] Lines(string file) => File.Exists(file) ? File.ReadAllLines(file) : [];

    private static string Executable(string folder, string name, string content)
    {
        var file = Path.Combine(folder, name);
        File.WriteAllText(file, content);
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return file;
    }
}
