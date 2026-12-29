using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Juker.CiTests.Workflows;
using Xunit;
using YamlDotNet.RepresentationModel;

namespace Juker.CiTests.Server;

/// <summary>O arquivo que cria o servidor, <c>deploy/servidor/cloud-init.yaml</c>, como o cloud-init o lê.</summary>
[Trait("Category", "Unit")]
public sealed partial class CloudInitTests
{
    private const string KeyMark = "COLE_AQUI_A_CHAVE_PUBLICA";
    private const string PublicKey = "ssh-ed25519 AAAAchaveinventada pessoa@exemplo";
    private const string PackageFolder = "/opt/juker/deploy";

    private static readonly string[] PasswordKeys = ["passwd", "plain_text_passwd", "hashed_passwd", "password", "chpasswd"];
    private static readonly string[] Packages = ["docker.io", "docker-compose-v2", "ufw", "unattended-upgrades", "curl"];

    [Fact]
    [Trait("Spec", "SPEC-0006:UT-01")]
    public void So_o_juker_entra_e_so_com_a_chave_da_pessoa()
    {
        // Dado o arquivo com a chave no lugar da marca, que aparece uma vez
        var text = ReadFile();
        text.Split('\n')[0].Should().Be("#cloud-config", "sem essa linha o cloud-init ignora o arquivo");
        Regex.Count(text, KeyMark, RegexOptions.None, TimeSpan.FromSeconds(1)).Should().Be(1);
        var config = Load(text);

        // Então há um usuário só, sem senha, que administra o servidor e o Docker
        var user = config.Child("users").Items().Should().ContainSingle("nem o usuário padrão do Ubuntu é criado").Subject;
        user.Text("name").Should().Be("juker");
        user.Text("lock_passwd").Should().Be("true");
        user.Child("groups").Texts().SelectMany(groups => groups.Split(',', StringSplitOptions.TrimEntries))
            .Should().BeEquivalentTo("sudo", "docker");
        string.Join(' ', user.Child("sudo").Texts()).Should().Contain("NOPASSWD", "ele não tem senha para digitar");
        user.Child("ssh_authorized_keys").Texts().Should().Equal(PublicKey);

        // E ninguém entra com senha nem como root
        config.Text("ssh_pwauth").Should().Be("false");
        config.Text("disable_root").Should().Be("true");
        AllKeys(config).Should().NotContain(PasswordKeys);
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:UT-01")]
    public void Instala_os_pacotes_atualiza_o_sistema_e_reinicia_as_7_da_manha()
    {
        var config = Load(ReadFile());

        config.Child("packages").Texts().Should().Contain(Packages);
        config.Text("package_update").Should().Be("true");
        config.Text("package_upgrade").Should().Be("true");
        config.Text("timezone").Should().Be("America/Sao_Paulo");
        var files = string.Join('\n', config.Child("write_files").Items().Select(file => file.Text("content")));
        files.Should().MatchRegex(AutomaticReboot()).And.MatchRegex(RebootTime());
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:UT-01")]
    public void Firewall_libera_so_22_80_e_443_antes_de_ser_ligado()
    {
        var commands = Commands(Load(ReadFile()));

        // As portas, cada uma num "ufw allow 22/tcp" ou juntas em "ufw allow 22,80,443/tcp"
        var rules = commands.Where(command => FirewallOpening().IsMatch(command)).ToList();
        rules.Should().OnlyContain(rule => TcpPorts().IsMatch(rule));
        rules.SelectMany(rule => TcpPorts().Match(rule).Groups["ports"].Value.Split(','))
            .Should().BeEquivalentTo("22", "80", "443");

        // E só depois ele é ligado, sem perguntar
        var enabled = commands.IndexOf("ufw --force enable");
        enabled.Should().BeGreaterThan(commands.IndexOf(rules[^1]), "ligado antes, ele fecharia o SSH");
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:UT-01")]
    public void Copia_roda_as_4h30_de_Sao_Paulo_como_juker_e_so_com_o_env_no_lugar()
    {
        var config = Load(ReadFile());
        var commands = Commands(config);

        // O temporizador tem as duas linhas e é ligado já na criação, e não só no próximo reinício
        var timer = Unit(config, "juker-copia.timer");
        timer.Should().Contain(["OnCalendar=*-*-* 04:30:00 America/Sao_Paulo", "Persistent=true", "WantedBy=timers.target"]);
        commands.Should().Contain("systemctl enable --now juker-copia.timer");

        // E o serviço roda como juker um script que existe
        var service = Unit(config, "juker-copia.service");
        service.Should().Contain(["User=juker", $"ConditionPathExists={PackageFolder}/.env"]);
        var command = service.Should().ContainSingle(line => line.StartsWith("ExecStart=", StringComparison.Ordinal)).Subject;
        command.Should().Be($"ExecStart={PackageFolder}/servidor/copia-diaria.sh");
        File.Exists(RepositoryPaths.Combine("deploy", "servidor", "copia-diaria.sh")).Should().BeTrue("é o script que o serviço roda");

        // E a pasta do pacote é do juker, com permissão 750
        string.Join('\n', commands.Where(line => line.Contains(PackageFolder, StringComparison.Ordinal)))
            .Should().Contain("750").And.Contain("juker");
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:UT-01")]
    public void Copia_espera_o_Postgres_quando_o_servidor_acaba_de_ligar()
    {
        // Com Persistent=true, a cópia perdida roda assim que o servidor liga, antes de o banco se recuperar
        var service = Unit(Load(ReadFile()), "juker-copia.service");
        var wait = service.Should()
            .ContainSingle(line => line.StartsWith("ExecStartPre=", StringComparison.Ordinal), "o banco precisa estar pronto antes da cópia").Subject;

        wait.Should().StartWith("ExecStartPre=-", "se a espera falhar, a cópia roda mesmo assim, e é ela que avisa");
        wait.Should().Contain("docker compose").And.Contain(PackageFolder);
        wait.Split(' ').Should().Contain(["up", "--wait", "--no-recreate"]).And.EndWith("postgres", "só o banco sobe");
    }

    private static string ReadFile()
    {
        var path = RepositoryPaths.Combine("deploy", "servidor", "cloud-init.yaml");
        File.Exists(path).Should().BeTrue("o servidor é criado com o deploy/servidor/cloud-init.yaml");
        return File.ReadAllText(path);
    }

    private static YamlNode Load(string text)
    {
        var stream = new YamlStream();
        using var reader = new StringReader(text.Replace(KeyMark, PublicKey, StringComparison.Ordinal));
        stream.Load(reader);
        return stream.Documents.Should().ContainSingle().Subject.RootNode;
    }

    // Os comandos da criação, um por um, na ordem: o runcmd aceita um texto ou uma lista de argumentos.
    private static List<string> Commands(YamlNode config) =>
    [
        .. config.Child("runcmd").Items()
            .SelectMany(item => item is YamlScalarNode ? CommandEnd().Split(item.Text()!) : [string.Join(' ', item.Texts())])
            .Select(command => command.Trim())
            .Where(command => command.Length > 0),
    ];

    private static string[] Unit(YamlNode config, string name)
    {
        var file = config.Child("write_files").Items().Should()
            .ContainSingle(item => item.Text("path") == $"/etc/systemd/system/{name}", "o {0} é escrito na criação", name).Subject;
        return [.. file.Text("content")!.Split('\n').Select(line => line.Trim())];
    }

    private static IEnumerable<string> AllKeys(YamlNode node) => node switch
    {
        YamlMappingNode mapping => mapping.Entries().SelectMany(entry => AllKeys(entry.Value).Prepend(entry.Key)),
        YamlSequenceNode sequence => sequence.Children.SelectMany(AllKeys),
        _ => [],
    };

    [GeneratedRegex(@"\r?\n|&&|;", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CommandEnd();

    [GeneratedRegex(@"^ufw\b.*\b(allow|limit)\b(?!.*\boutgoing\b)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FirewallOpening();

    [GeneratedRegex(@"^ufw (allow|limit) (?<ports>\d+(,\d+)*)/tcp$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TcpPorts();

    [GeneratedRegex(@"^\s*Unattended-Upgrade::Automatic-Reboot\s+""true"";", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AutomaticReboot();

    [GeneratedRegex(@"^\s*Unattended-Upgrade::Automatic-Reboot-Time\s+""07:00"";", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RebootTime();
}
