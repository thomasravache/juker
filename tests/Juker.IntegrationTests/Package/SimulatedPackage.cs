using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using AwesomeAssertions;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Os scripts de verdade, com um <c>docker</c> e um <c>dotnet</c> falsos na frente do <c>PATH</c>: nada sobe. Os falsos anotam
/// o que receberam e param ou falham onde o teste manda, e assim um sinal chega sempre no mesmo ponto do script. Uma imagem
/// <c>juker:ruim…</c> nunca fica pronta, e uma cópia inteira do banco é um arquivo com a palavra <c>dados</c>. Toda consulta a um banco
/// responde 1. O <c>sleep</c> também é falso: dorme pouco entre uma pergunta e outra, sem mudar os prazos, que os scripts contam no
/// relógio.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class SimulatedPackage : IDisposable
{
    /// <summary>A pergunta do script a uma imagem ruim, no formato das chamadas: <c>imagem do .env|comando</c>.</summary>
    private const string BadImageAnswer = "juker:ruim*|*wget*";

    // Só contra impasse: nada aqui espera por rede nem por contêiner.
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(20);

    // Aqui a pergunta é a um arquivo: dá para fazê-la muitas vezes.
    private static readonly TimeSpan Often = TimeSpan.FromMilliseconds(25);

    private const string FakeSleep = """
        #!/usr/bin/env bash
        exec /usr/bin/sleep 0.05

        """;

    // Como o docker de verdade: volta a ouvir INT e TERM mesmo quando nasce com os dois ignorados (o HUP, não), e o
    // "compose up" não sobe nada se não consegue escrever na tela.
    // Em ".estado" fica o que mudaria de verdade: o que derruba ou cria vale assim que chega; o que sobe ou apaga, só no fim.
    // Quem espera desiste se a pasta do teste sumir: nada sobra rodando.
    private const string FakeTool = """
        #!/usr/bin/env bash
        [[ -n "${REARMADO:-}" ]] || REARMADO=1 exec env --default-signal=INT,TERM "$0" "$@"
        imagem="$(sed -n 's/^JUKER_IMAGE=//p' .env 2> /dev/null | tail -n 1)"
        chamada="$imagem|$*"
        printf '%s\n' "$chamada" >> "$0.chamadas"

        case "$*" in
          publish*) printf 'parcial' > "${@: -1}/parcial" ;;
          "compose up "*) echo 'Container juker  Started' >&2 || exit 255 ;;
          *pg_dump*) printf 'dados' ;;
          *"pg_restore -f /dev/null") [[ "$(cat)" == dados ]] || exit 1 ;;
          *"create database juker_nova"*) touch "$0.estado/juker_nova" ;;
          "compose stop juker") rm -f "$0.estado/no-ar" ;;
          *printenv*) echo https://juker.internal ;;
          *" psql "*[Ss][Ee][Ll][Ee][Cc][Tt]*) echo 1 ;;
        esac

        if [[ -e "$0.servidor" ]]; then
          (while [[ -e "$0.servidor" ]]; do sleep 0.05; done) < /dev/null > /dev/null 2>&1 &
        fi

        for parada in "$0".parada-*[0-9]; do
          [[ -e "$parada" && "$chamada" == $(< "$parada") ]] || continue
          mv "$parada" "$parada.chegou" 2> /dev/null || continue
          while [[ -e "$parada.chegou" ]]; do sleep 0.05; done
        done

        while IFS= read -r falha; do
          [[ "$chamada" != $falha ]] || exit 1
        done < "$0.falhas"
        case "$*" in
          "compose up -d") touch "$0.estado/no-ar" ;;
          *"drop database if exists juker_nova"*) rm -f "$0.estado/juker_nova" ;;
          *"juker_nova rename to juker"*) mv "$0.estado/juker_nova" "$0.estado/dados-trocados" ;;
        esac
        printf '%s\n' "$chamada" >> "$0.prontas"

        """;

    // Quem lê a tela fecha a ponta dele quando o arquivo aparece: daí em diante, todo echo do script falha.
    private const string ScreenThatCloses = """
        > >(
          exec > /dev/null 2>&1
          until [[ -e "$0.fechar" || ! -d "${0%/*}" ]]; do sleep 0.05; done
          exec 0<&-
          touch "$0.fechada"
        ) 2>&1
        """;

    // A pessoa que ainda não respondeu: a resposta só chega quando o arquivo aparece.
    private const string AnswerThatWaits = """
        < <(
          until [[ -e "$0.resposta" || ! -d "${0%/*}" ]]; do sleep 0.05; done
          cat "$0.resposta"
        )
        """;

    private readonly string _docker;
    private readonly string _dotnet;
    private readonly string _screen;
    private readonly Dictionary<string, string> _stops = new(StringComparer.Ordinal);

    public SimulatedPackage()
    {
        var bin = Directory.CreateDirectory(Path.Combine(Folder.Elsewhere, "bin")).FullName;
        _screen = Path.Combine(Folder.Elsewhere, "tela");
        _docker = Tool(bin, "docker");
        _dotnet = Tool(bin, "dotnet");
        Executable(Path.Combine(bin, "sleep"), FakeSleep);
        Folder.SetVariable("JUKER_DOMAIN", "juker.internal");
        FailWhen(BadImageAnswer);
    }

    public PackageFolder Folder { get; } = new();

    public string? Image => Folder.Variable("JUKER_IMAGE");

    /// <summary>As chamadas ao <c>docker</c>, na ordem, como <c>imagem do .env|comando</c>.</summary>
    public string[] Calls => Lines($"{_docker}.chamadas");

    /// <summary>As chamadas ao <c>docker</c> que foram até o fim e deram certo.</summary>
    public string[] Completed => Lines($"{_docker}.prontas");

    /// <summary>O que estaria de pé: <c>no-ar</c>, o banco <c>juker_nova</c> e <c>dados-trocados</c>.</summary>
    public string[] State => [.. Directory.GetFiles($"{_docker}.estado").Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];

    /// <summary>O <c>docker</c> passa a falhar nas chamadas que combinam com um destes padrões do Bash.</summary>
    public void FailWhen(params string[] patterns) => File.WriteAllLines($"{_docker}.falhas", patterns);

    /// <summary>A próxima chamada que combina com o padrão para no meio, até o <see cref="Release"/> ou um sinal.</summary>
    public string StopAt(string pattern) => StopAt(_docker, pattern);

    /// <summary>O mesmo, para a montagem da imagem.</summary>
    public string StopAtPublish() => StopAt(_dotnet, "*publish*");

    /// <summary>A montagem passa a deixar um processo rodando depois dela, como os servidores de compilação do .NET.</summary>
    public void LeaveBuildServer() => File.WriteAllText($"{_dotnet}.servidor", "");

    /// <summary>As variáveis de quem monta a imagem: um código de mentira e uma pasta temporária só deste pacote.</summary>
    public Dictionary<string, string> BuildEnvironment()
    {
        var code = Path.Combine(Folder.Elsewhere, "codigo");
        var host = Directory.CreateDirectory(Path.Combine(code, "src", "Juker.Host")).FullName;
        File.WriteAllText(Path.Combine(host, "Juker.Host.csproj"), "");
        return new(StringComparer.Ordinal)
        {
            ["JUKER_REPO"] = code,
            ["TMPDIR"] = Directory.CreateDirectory(Path.Combine(Folder.Elsewhere, "temporaria")).FullName,
        };
    }

    public static void Release(string stop) => File.Delete($"{stop}.chegou");

    public async Task ArrivedAsync(string stop, CancellationToken cancellationToken) => await HappensAsync(
        () => File.Exists($"{stop}.chegou"), $"o script precisa chegar a esta chamada: {_stops[stop]}", cancellationToken);

    /// <summary>Espera o <c>restaurar.sh</c> conferir a cópia, o último passo antes da pergunta.</summary>
    public Task CheckedAsync(CancellationToken cancellationToken) => HappensAsync(
        () => Completed.Any(call => call.EndsWith("pg_restore -f /dev/null", StringComparison.Ordinal)),
        "o restaurar.sh precisa conferir a cópia",
        cancellationToken);

    /// <summary>Espera o script perguntar por uma imagem que nunca fica pronta.</summary>
    public Task WaitingAsync(CancellationToken cancellationToken) => HappensAsync(
        () => Calls.Any(call => call.StartsWith("juker:ruim", StringComparison.Ordinal) && call.Contains("wget", StringComparison.Ordinal)),
        "o script precisa chegar à espera da imagem ruim",
        cancellationToken);

    /// <summary>Põe a versão no ar pelo próprio script, para ele saber que ela ficou pronta, e esquece as chamadas.</summary>
    public async Task PutOnAirAsync(string image, CancellationToken cancellationToken)
    {
        var result = await RunAsync("atualizar.sh", [image], cancellationToken);
        result.ExitCode.Should().Be(0, "{0} precisa ficar no ar antes. Tela:\n{1}", image, result.Screen);
        File.Delete($"{_docker}.chamadas");
        File.Delete($"{_docker}.prontas");
    }

    /// <summary>
    /// Roda o script. O <paramref name="whileRunning"/> recebe o número do processo dele. Com <paramref name="screenCloses"/>,
    /// a tela vai para um leitor que o <see cref="CloseScreenAsync"/> manda embora, e o resultado vem sem ela. Com
    /// <paramref name="answerWaits"/>, a resposta da pergunta só chega no <see cref="Answer"/>.
    /// </summary>
    public Task<ScriptResult> RunAsync(
        string script,
        IEnumerable<string> arguments,
        CancellationToken cancellationToken,
        Func<int, Task>? whileRunning = null,
        IReadOnlyDictionary<string, string>? environment = null,
        bool screenCloses = false,
        bool answerWaits = false)
    {
        var variables = new Dictionary<string, string>(environment ?? new Dictionary<string, string>(StringComparer.Ordinal), StringComparer.Ordinal)
        {
            ["COMPOSE_PROJECT_NAME"] = Folder.Project,
            ["PATH"] = $"{Path.GetDirectoryName(_docker)}:{Environment.GetEnvironmentVariable("PATH")}",
        };
        return ChildProcess.RunAsync(
            "bash",
            ["-c", ChildProcess.OwnGroup + (screenCloses ? ScreenThatCloses : "") + (answerWaits ? AnswerThatWaits : ""), _screen, Path.Combine(Folder.Deploy, script), .. arguments],
            Folder.Elsewhere,
            cancellationToken,
            Encoding.UTF8.GetBytes("RESTAURAR\n"),
            variables,
            whileRunning);
    }

    /// <summary>Fecha a tela, como quem perde a conexão com o servidor.</summary>
    public async Task CloseScreenAsync(CancellationToken cancellationToken)
    {
        await File.WriteAllTextAsync($"{_screen}.fechar", "", cancellationToken);
        await HappensAsync(() => File.Exists($"{_screen}.fechada"), "a tela precisa fechar", cancellationToken);
    }

    /// <summary>A pessoa digita RESTAURAR.</summary>
    public void Answer()
    {
        // Com outro nome até estar inteiro: quem espera lê assim que ele aparece.
        File.WriteAllText($"{_screen}.digitando", "RESTAURAR\n");
        File.Move($"{_screen}.digitando", $"{_screen}.resposta", overwrite: true);
    }

    /// <summary>Espera a condição, que pode ser rodar um script, ou o prazo. Devolve se ela aconteceu.</summary>
    public static Task<bool> WaitUntilAsync(Func<Task<bool>> condition, CancellationToken cancellationToken) =>
        BarPackage.WaitUntilAsync(condition, Deadline, cancellationToken, Often);

    public void Dispose() => Folder.Dispose();

    private static async Task HappensAsync(Func<bool> condition, string reason, CancellationToken cancellationToken) =>
        (await WaitUntilAsync(() => Task.FromResult(condition()), cancellationToken)).Should().BeTrue(reason);

    private static string[] Lines(string file) => File.Exists(file) ? File.ReadAllLines(file) : [];

    private static string Tool(string bin, string name)
    {
        var tool = Path.Combine(bin, name);
        Executable(tool, FakeTool);
        File.WriteAllText($"{tool}.falhas", "");
        Directory.CreateDirectory($"{tool}.estado");
        return tool;
    }

    private static void Executable(string file, string content)
    {
        File.WriteAllText(file, content);
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private string StopAt(string tool, string pattern)
    {
        var stop = string.Create(CultureInfo.InvariantCulture, $"{tool}.parada-{_stops.Count + 1}");
        _stops[stop] = pattern;
        File.WriteAllText(stop, pattern);
        return stop;
    }
}
