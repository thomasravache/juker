using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Package.Backblaze;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Quem cuida das cópias: uma conta do computador, com o <c>buscar-copias.sh</c> do repositório numa pasta do código, a conta dela no B2
/// falso e as duas verificações no serviço de sinal falso. O programa só tem trocados o endereço do B2 e as duas esperas.
/// </summary>
/// <remarks>
/// Toda vez que o programa roda, o <c>strace</c> anota os programas que ele chama, e a tela e os argumentos são conferidos: nenhum segredo
/// pode aparecer neles.
/// </remarks>
[UnsupportedOSPlatform("windows")]
internal sealed class BackupOwner : IAsyncDisposable
{
    /// <summary>A primeira linha de um arquivo cifrado pelo <c>age</c>.</summary>
    private const string EncryptedHeader = "age-encryption.org/v1";

    /// <summary>Quantos segundos o programa dos testes espera por uma resposta do B2 e por um download parado.</summary>
    public const int Patience = 5;

    /// <summary>Para o <see cref="BreakAsync"/>: ninguém atende no endereço do B2.</summary>
    public const string NoConnection = "sem conexão";

    /// <summary>Para o <see cref="BreakAsync"/>: a pasta das cópias não deixa gravar.</summary>
    public const string NoPermissionHere = "sem permissão para gravar aqui";

    /// <summary>Para o <see cref="BreakAsync"/>, no lugar do status: o B2 recebe o pedido e fica calado.</summary>
    public const int NeverAnswers = -1;

    // O código de saída de quem o timeout precisou matar
    private const int Killed = 137;

    private const string SecretIdentity = "AGE-SECRET-KEY-";

    // A pasta tem espaço e acento: o agendamento guarda este caminho.
    private const string Code = "meus códigos/juker";

    private readonly SharedPersonComputer _computer;
    private readonly bool _ownsServices;
    private int _runs;

    private BackupOwner(SharedPersonComputer computer, FakeBackblaze b2, FakeSignals signals, bool ownsServices)
    {
        _computer = computer;
        _ownsServices = ownsServices;
        B2 = b2;
        Signals = signals;
        CopyCheck = signals.NewCheck();
        SearchCheck = signals.NewCheck();
        User = $"pessoa-{PackageFolder.RandomLetters()}";
        Home = $"/home/{User}";
    }

    public FakeBackblaze B2 { get; }

    public FakeSignals Signals { get; }

    /// <summary>A verificação da cópia, que o servidor chama.</summary>
    public string CopyCheck { get; }

    /// <summary>A verificação da busca, que este computador chama.</summary>
    public string SearchCheck { get; }

    public string User { get; }

    public string Home { get; }

    public string UserId { get; private set; } = "";

    /// <summary>A senha da chave que abre as cópias, sorteada.</summary>
    public string Password { get; init; } = $"frase {RandomNumberGenerator.GetHexString(12, lowercase: true)}";

    /// <summary>As variáveis que esta pessoa já tinha exportado antes de chamar o programa.</summary>
    public IReadOnlyDictionary<string, string> Exported { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public string Copies => $"{Home}/juker-copias";

    public string Settings => $"{Home}/.config/juker-copias";

    /// <summary>Os sinais da busca, na ordem.</summary>
    public IReadOnlyList<(string Kind, string Body)> SearchPings => [.. Signals.PingsOf(SearchCheck).Select(ping => (ping.Kind, ping.Body.Trim()))];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private string Program => $"{Home}/{Code}/deploy/servidor/buscar-copias.sh";

    private Dictionary<string, string> Environment => new(Exported, StringComparer.Ordinal)
    {
        ["HOME"] = Home,
        ["USER"] = User,
        ["PATH"] = "/usr/local/bin:/usr/bin:/bin",
        ["LANG"] = "C.UTF-8",
        ["TERM"] = "xterm-256color",
        ["SHELL"] = "/bin/bash",
        ["XDG_RUNTIME_DIR"] = $"/run/user/{UserId}",
        ["DBUS_SESSION_BUS_ADDRESS"] = $"unix:path=/run/user/{UserId}/bus",
    };

    /// <summary>Uma pessoa que ainda não ligou as cópias, com o B2 e o serviço de sinal vazios.</summary>
    public static async Task<BackupOwner> StartAsync(SharedPersonComputer computer)
    {
        await computer.ReadyAsync();
        return await PreparedAsync(new BackupOwner(computer, await FakeBackblaze.StartAsync(Cancellation), await FakeSignals.StartAsync(Cancellation), ownsServices: true));
    }

    /// <summary>A mesma pessoa noutro computador: outra pasta pessoal, com a mesma conta no B2, o mesmo serviço e a mesma senha.</summary>
    public static Task<BackupOwner> OnNewComputerAsync(BackupOwner same) =>
        PreparedAsync(new BackupOwner(same._computer, same.B2, same.Signals, ownsServices: false) { Password = same.Password });

    /// <summary>Uma pessoa com as cópias ligadas.</summary>
    /// <param name="keepsClock">O agendamento fica valendo. Sem isto ele para, para não tocar no meio do teste se a hora dele chegar.</param>
    public static async Task<BackupOwner> InstalledAsync(SharedPersonComputer computer, bool keepsClock = false)
    {
        var owner = await StartAsync(computer);
        try
        {
            (await owner.InstallAsync()).ShouldSucceed();
            if (!keepsClock)
            {
                await owner.ShellAsync("systemctl --user stop '*.timer'");
            }

            owner.Signals.Forget();
            return owner;
        }
        catch
        {
            await owner.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _computer.RunAsync($"loginctl disable-linger {User}; systemctl stop user@{UserId}.service", CancellationToken.None);
        if (_ownsServices)
        {
            await B2.DisposeAsync();
            await Signals.DisposeAsync();
        }
    }

    /// <summary>As respostas de sempre: a chave mestra certa, os dois endereços de sinal e a senha, quantas vezes ela for pedida.</summary>
    public ComputerReply[] Answers(string? masterKey = null, string? password = null) =>
    [
        new(ComputerQuestions.Password, password ?? Password, 6),
        new(ComputerQuestions.SearchSignal, Signals.AddressFromContainer(SearchCheck)),
        new(ComputerQuestions.CopySignal, Signals.AddressFromContainer(CopyCheck)),
        new(ComputerQuestions.MasterId, B2.Master.Id),
        new(ComputerQuestions.MasterKey, masterKey ?? B2.Master.Secret),
    ];

    /// <summary><c>instalar</c>, com as respostas de sempre.</summary>
    /// <param name="secondCopy">O arquivo da segunda via, que saiu do cofre.</param>
    public Task<ComputerSession> InstallAsync(string? secondCopy = null) => RunAsync(secondCopy is null ? ["instalar"] : ["instalar", secondCopy], Answers());

    /// <summary>Troca o endereço do B2 no programa instalado, e encurta as esperas dele por uma resposta e por um download parado.</summary>
    public async Task SetAddressAsync(string address)
    {
        // Quem escreve é o root; o arquivo continua sendo da pessoa
        await _computer.ShellAsync(
            $"bash /falso/instalar.sh /codigo/deploy/servidor/buscar-copias.sh '{Program}' 'B2={address}' ESPERA_RESPOSTA={Patience} ESPERA_PARADA={Patience} && chown {User}: '{Program}'", Cancellation);
    }

    /// <summary>Roda o programa num terminal de verdade, respondendo ao que ele pergunta.</summary>
    public async Task<ComputerSession> RunAsync(string[] arguments, params ComputerReply[] replies)
    {
        var record = NewRecord();
        var request = JsonSerializer.SerializeToUtf8Bytes(new
        {
            comando = Traced(record, arguments),
            ambiente = Environment,
            pasta = Home,
            limite = 90,
            regras = replies.Select(reply => new { quando = reply.When, envia = $"{reply.Send}\n", vezes = reply.Times }),
        });
        var result = await _computer.RunAsAsync(User, Environment, ["python3", "-I", "/falso/terminal.py"], Cancellation, request);
        result.ExitCode.Should().Be(0, "o terminal do teste precisa funcionar: {0}", result.Screen);

        using var answer = JsonDocument.Parse(result.Output);
        var root = answer.RootElement;
        var screen = root.GetProperty("tela").GetString()!;
        root.GetProperty("sem_resposta").GetString().Should().BeNull("o teste sabe responder a toda pergunta. Tela:\n{0}", screen);
        root.GetProperty("venceu").GetBoolean().Should().BeFalse("o programa termina em 90 s. Tela:\n{0}", screen);
        await ShouldHideSecretsAsync(screen, record);
        return new ComputerSession(
            root.GetProperty("saida").GetInt32(), screen, [.. root.GetProperty("respostas").EnumerateArray().Select(each => replies[each.GetProperty("regra").GetInt32()].When)]);
    }

    /// <summary><c>buscar</c>, como o relógio o chama: sem terminal e sem ninguém para responder.</summary>
    public async Task<ComputerSession> FetchAsync()
    {
        var record = NewRecord();
        var result = await _computer.RunAsAsync(User, Environment, ["timeout", "--signal=KILL", "60", "setsid", "--wait", .. Traced(record, "buscar")], Cancellation);
        result.ExitCode.Should().NotBe(Killed, "buscar termina sozinho, mesmo sem resposta. Tela:\n{0}", result.Screen);
        await ShouldHideSecretsAsync(result.Screen, record);
        return new ComputerSession(result.ExitCode, result.Screen, []);
    }

    /// <summary>Começa a buscar e morre, sem aviso, quando a primeira cópia está a caminho.</summary>
    public async Task FetchAndDieAsync()
    {
        B2.Hold(FakeBackblaze.DownloadOperation);
        var fetch = _computer.RunAsAsync(User, Environment, ["setsid", "--wait", Program, "buscar"], Cancellation);
        await B2.ArrivedAsync(FakeBackblaze.DownloadOperation, 1, Cancellation);
        await _computer.ShellAsync($"pkill -KILL -u {User} -f 'buscar-copias.sh'; pkill -KILL -u {User} curl || true", Cancellation);
        await fetch;
        B2.Recover();
    }

    /// <summary>A partir de agora o B2, ou este computador, falha desta operação em diante, com este status.</summary>
    public async Task BreakAsync(string operation, int status = 0, string code = "falha_do_teste")
    {
        switch (operation, status)
        {
            case (NoConnection, _):
                await SetAddressAsync("http://127.0.0.1:9");
                break;
            case (NoPermissionHere, _):
                await _computer.ShellAsync($"chown root {Copies} && chmod 755 {Copies}", Cancellation);
                break;
            case (_, NeverAnswers):
                B2.Hold(operation);
                break;
            default:
                B2.Fail(operation, status, code);
                break;
        }
    }

    /// <summary>Desfaz o <see cref="BreakAsync"/>.</summary>
    public async Task RepairAsync()
    {
        B2.Recover();
        await SetAddressAsync(B2.AddressFromContainer);
        await _computer.ShellAsync($"chown {User} {Copies} && chmod 700 {Copies}", Cancellation);
    }

    /// <summary>Exatamente estas cópias aqui, com os bytes de quando foram feitas e só para a pessoa. Nenhum pedaço, nem escondido.</summary>
    public async Task ShouldHaveAsync(params BackupFile[] copies)
    {
        var here = await CopiesHereAsync();
        here.Should().BeEquivalentTo(copies.ToDictionary(copy => copy.Name, copy => ("600", copy.Hash), StringComparer.Ordinal));
    }

    /// <summary>As cópias deste computador: o nome, a permissão e o SHA-256 de cada arquivo da pasta, também dos escondidos.</summary>
    public async Task<IReadOnlyDictionary<string, (string Mode, string Hash)>> CopiesHereAsync()
    {
        var lines = await LinesAsync(
            $"""
            [ ! -d {Copies} ] || find {Copies} -type f -printf '%m %P\n' | while read -r modo nome; do
              echo "$modo $(sha256sum < {Copies}/"$nome" | cut -c 1-64) $nome"
            done
            """);
        return lines.Select(line => line.Split(' ', 3)).ToDictionary(parts => parts[2], parts => (parts[0], parts[1]), StringComparer.Ordinal);
    }

    /// <summary>Tudo o que há na pasta pessoal, com a permissão, a hora e os bytes. Dois retratos iguais: nada mudou.</summary>
    /// <param name="except">Um caminho que fica de fora.</param>
    public Task<string[]> SnapshotAsync(string except = "nada") => LinesAsync(
        $$"""
        find {{Home}} /tmp /var/tmp /dev/shm -user {{User}} -not -path '{{Home}}/{{except}}*' -not -path '{{Home}}/.local/share/systemd/*' \
          \( -type f -printf '%m %T@ %p ' -exec sha256sum {} \; -o -printf '%y %m %p %l\n' \) | LC_ALL=C sort
        """);

    public Task PutAsync(string path, byte[] content, string mode = "600") =>
        ShellAsync($"mkdir -p -m 700 \"$(dirname '{path}')\" && cat > '{path}' && chmod {mode} '{path}'", content);

    /// <summary>Põe uma cópia que este computador já tinha, com a hora de agora no arquivo: a idade dela é a do nome.</summary>
    public Task PutCopyAsync(BackupFile copy) => PutAsync($"{Copies}/{copy.Name}", copy.Content);

    /// <summary>Põe a cópia com um byte trocado no meio: o disco a estragou depois de ela chegar.</summary>
    public Task PutDamagedCopyAsync(BackupFile copy)
    {
        byte[] damaged = [.. copy.Content];
        damaged[damaged.Length / 2] ^= 1;
        return PutAsync($"{Copies}/{copy.Name}", damaged);
    }

    /// <summary>O servidor envia uma cópia, na hora dela, e o B2 marca a mesma hora.</summary>
    public B2Version Send(BackupFile copy, TimeSpan delay = default) => B2.AddFile(Bucket(), copy.Name, copy.Content, copy.At + delay);

    public B2Bucket Bucket() => B2.Buckets.Single();

    /// <summary>As cinco linhas que vão para o <c>.env</c> do servidor, sem as aspas, e o arquivo em que estão. O modelo do pacote, com
    /// elas vazias, não conta.</summary>
    public async Task<(string File, IReadOnlyDictionary<string, string> Values)> ServerLinesAsync()
    {
        var file = (await LinesAsync($"grep -rl '^COPIA_B2_CHAVE=.' {Home}")).Should().ContainSingle("as linhas do servidor ficam num arquivo só").Subject;
        var values = (await LinesAsync($"grep = '{file}' | grep -v '^#'")).Select(line => line.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => pair[1].Trim('\'', '"'), StringComparer.Ordinal);
        return (file, values);
    }

    /// <summary>A chave que abre as cópias, como ficou no disco.</summary>
    public async Task<string> IdentityAsync() =>
        (await LinesAsync($"find {Settings} -type f -exec grep -laE '^({EncryptedHeader}|-----BEGIN AGE ENCRYPTED FILE-----)' {{}} +"))
            .Should().ContainSingle("a chave que abre as cópias fica cifrada com a senha").Subject;

    /// <summary>Cifra como o servidor: só com a chave pública.</summary>
    public async Task<byte[]> EncryptAsync(byte[] content)
    {
        var (_, values) = await ServerLinesAsync();
        return Convert.FromBase64String(await _computer.ShellAsync($"set -o pipefail; age -r '{values["COPIA_CHAVE_PUBLICA"]}' | base64 -w 0", Cancellation, content));
    }

    public async Task<byte[]> ReadAsync(string path) => Convert.FromBase64String(await ShellAsync($"base64 -w 0 < '{path}'"));

    /// <summary>O que um comando da própria pessoa mostra. Ele faz parte do teste.</summary>
    public async Task<string> ShellAsync(string command, byte[]? input = null)
    {
        var result = await _computer.RunAsAsync(User, Environment, ["bash", "-c", command], Cancellation, input);
        result.ExitCode.Should().Be(0, "'{0}' precisa funcionar. Tela:\n{1}", command, result.Screen);
        return result.Output.TrimEnd('\n');
    }

    public async Task<string[]> LinesAsync(string command) => (await ShellAsync(command)).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Nenhuma chave, senha, código de acesso ou endereço de sinal neste texto.</summary>
    public void ShouldHideSecrets(string text, string where)
    {
        string[] keys = [.. B2.Secrets];
        string[] secrets =
        [
            .. keys, Password, CopyCheck, SearchCheck, SecretIdentity,
            .. B2.Keys.Append(B2.Master).Select(key => Convert.ToBase64String(Encoding.UTF8.GetBytes($"{key.Id}:{key.Secret}"))),
        ];
        foreach (var secret in secrets)
        {
            text.Contains(secret, StringComparison.OrdinalIgnoreCase).Should().BeFalse("{0} não mostra segredo, e mostrou um que começa com {1}", where, secret[..6]);
        }
    }

    // A conta, com a tarefa agendada valendo mesmo sem ninguém na tela, e o código numa pasta dela.
    private static async Task<BackupOwner> PreparedAsync(BackupOwner owner)
    {
        try
        {
            owner.UserId = await owner._computer.ShellAsync(
                $"""
                set -e
                useradd --create-home --shell /bin/bash {owner.User}
                mkdir -p '{owner.Home}/{Code}'
                cp -r /codigo/deploy '{owner.Home}/{Code}/deploy'
                chown -R {owner.User}: {owner.Home}
                loginctl enable-linger {owner.User}
                numero="$(id -u {owner.User})"
                systemctl start "user@$numero.service"
                echo "$numero"
                """,
                Cancellation);
            await owner.SetAddressAsync(owner.B2.AddressFromContainer);
            return owner;
        }
        catch
        {
            await owner.DisposeAsync();
            throw;
        }
    }

    // Cada vez com o seu: duas podem rodar juntas.
    private string NewRecord() => $"/tmp/programas-{User}-{Interlocked.Increment(ref _runs)}";

    // O -v mostra também o ambiente de cada programa, que outro programa da mesma pessoa consegue ler.
    private string[] Traced(string record, params string[] arguments) =>
        ["/usr/bin/strace", "-f", "-v", "-qq", "-e", "trace=execve", "-e", "signal=none", "-s", "1000000", "-o", record, Program, .. arguments];

    private async Task ShouldHideSecretsAsync(string screen, string record)
    {
        ShouldHideSecrets(screen, "a tela");
        var programs = await ShellAsync($"cat {record}; rm -f {record}");
        programs.Should().Contain("buscar-copias.sh", "é a prova de que os programas são anotados. Tela:\n{0}", screen).And.Contain($"HOME={Home}");
        ShouldHideSecrets(programs, "a lista de processos, com os argumentos e o ambiente de cada um,");
    }
}
