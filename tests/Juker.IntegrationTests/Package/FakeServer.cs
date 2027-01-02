using System.Runtime.Versioning;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O servidor do bar numa pasta desta máquina, alcançado por um <c>ssh</c> falso na frente do <c>PATH</c>. Ele anota o destino e o
/// comando, troca <c>/srv/apps/juker</c> pela pasta e roda o comando aqui, só com as variáveis que o servidor teria. O
/// <c>docker</c> do servidor é o de verdade. Nada sai desta máquina: o destino usa um nome que
/// nunca existe, e a pasta pessoal de quem roda o script é temporária.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class FakeServer : IDisposable
{
    public const string Destination = "juker@servidor.invalid";

    // Como o ssh de verdade, junta os argumentos num comando só. No corte, passa metade da cópia, a única resposta grande.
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
            bash -c "${comando//\/srv\/apps\/juker/"$pasta"}"
        }
        if [[ "$modo" == Normal ]]; then
          no_servidor
          exit
        fi

        tudo="$(mktemp "$casa/.corte-XXXXXX")"
        trap 'rm -f -- "$tudo"' EXIT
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

    private const string ServerDocker = """
        #!/usr/bin/env bash
        [[ "$1" != compose || ! -e "$0.sem-compose" ]] || exit 1
        export PATH="${PATH#*:}"
        exec docker "$@"

        """;

    private readonly string _root = Directory.CreateTempSubdirectory("juker-servidor-").FullName;
    private readonly string _ssh;

    /// <param name="package">O pacote que está no servidor. Sem ele, a pasta nasce vazia e lá nada sobe: o Compose falha.</param>
    public FakeServer(PackageFolder? package = null)
    {
        Deploy = package?.Deploy ?? Folder("servidor", "deploy");
        MachineHome = Folder("casa-desta-maquina");
        Home = Folder("servidor", "casa");
        var bin = Folder("bin");
        var serverBin = Folder("servidor", "bin");
        _ssh = Executable(bin, "ssh", FakeSsh);
        Executable(bin, "scp", Blocked);
        Executable(bin, "sftp", Blocked);
        var docker = Executable(serverBin, "docker", ServerDocker);
        if (package is null)
        {
            File.WriteAllText($"{docker}.sem-compose", "");
        }

        File.WriteAllLines(
            $"{_ssh}.servidor",
            [$"pasta='{Deploy}'", $"casa='{Home}'", $"programas='{serverBin}'", $"projeto='{package?.Project}'"]);
        Connection = ConnectionMode.Normal;
    }

    /// <summary>A pasta que faz o papel de <c>/srv/apps/juker</c>.</summary>
    public string Deploy { get; }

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

    /// <summary>Roda, a partir do pacote desta máquina, um script de <c>servidor/</c>.</summary>
    public async Task<ScriptResult> RunAsync(
        PackageFolder machine, string script, IEnumerable<string> arguments, CancellationToken cancellationToken, string answers = "")
    {
        await EnsureFakeAsync(cancellationToken);
        return await machine.RunAsync($"servidor/{script}", arguments, cancellationToken, answers, environment: Variables());
    }

    /// <summary>Os arquivos de uma pasta, com o caminho a partir dela.</summary>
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
