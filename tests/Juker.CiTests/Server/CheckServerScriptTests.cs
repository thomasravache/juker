using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Server;

/// <summary>O <c>conferir-servidor.sh</c>, num servidor de mentira que está certo ou tem uma coisa fora da regra.</summary>
[Trait("Category", "Unit")]
public sealed partial class CheckServerScriptTests
{
    private const string Script = "/codigo/deploy/servidor/conferir-servidor.sh";
    private const string Ok = "ok";
    private const string Warning = "aviso";
    private const string Serious = "grave";

    // Cada segredo do servidor de mentira tem esta palavra.
    private const string Secret = "segredo";

    // O que a linha de cada item diz, esteja ele certo ou errado.
    private const string SshPassword = "(?i)ssh.*senha|senha.*ssh";
    private const string SshRoot = "(?i)root";
    private const string DockerGroup = @"(?i)grupo\W+docker";
    private const string Sudo = "(?i)sudo";
    private const string Privileged = "(?i)privilegiado";
    private const string DockerSocket = @"docker\.sock";
    private const string Firewall = "(?i)firewall";
    private const string Port = "(?i)porta";
    private const string PrivateKey = "(?i)chave";
    private const string DeveloperLogin = "(?i)login";
    private const string Restart = "(?i)rein[ií]ci";
    private const string Updates = "(?i)correç";
    private const string Backup = "(?i)cópia";
    private const string DockerVersion = "(?i)docker.*(vers|atualiz)|(vers|atualiz).*docker";
    private const string Ubuntu = "Ubuntu";
    private const string Disk = "(?i)disco";

    private static readonly string[] Items =
    [
        SshPassword, SshRoot, DockerGroup, Sudo, Privileged, DockerSocket, Firewall, Port, PrivateKey, DeveloperLogin, Restart, Updates,
        Backup, DockerVersion, Ubuntu, Disk,
    ];

    // Tudo o que um contêiner, uma porta ou uma conta estranhos mudam no servidor certo.
    private static readonly Dictionary<string, Wrong> Cases = new(StringComparer.Ordinal)
    {
        ["SSH aceita senha"] = new(Serious, SshPassword, "", Sshd("passwordauthentication no", "passwordauthentication yes")),
        ["SSH aceita senha pela pergunta do teclado"] =
            new(Serious, SshPassword, "", Sshd("kbdinteractiveauthentication no", "kbdinteractiveauthentication yes")),
        ["root entra por SSH"] = new(Serious, SshRoot, "", Sshd("permitrootlogin no", "permitrootlogin yes")),
        ["root entra por SSH com chave"] = new(Serious, SshRoot, "", Sshd("permitrootlogin no", "permitrootlogin without-password")),

        ["conta no grupo docker"] = new(Serious, DockerGroup, "ana", "usermod -aG docker ana"),
        ["sudo sem senha"] = new(Serious, Sudo, "ana", SudoRule("ana", "(ALL : ALL) NOPASSWD: ALL")),
        ["publicador com sudo sem senha para tudo"] = new(Serious, Sudo, "publicador", SudoRule("publicador", "(ALL : ALL) NOPASSWD: ALL")),
        ["publicador com um programa a mais"] =
            new(Serious, Sudo, "publicador", SudoRule("publicador", "(root) NOPASSWD: /usr/local/sbin/publicar-app, /usr/bin/docker")),

        ["contêiner privilegiado"] = new(Serious, Privileged, "espiao-app-1", Container("espiao-app-1|espiao|app|sim||")),
        ["contêiner com docker.sock"] =
            new(Serious, DockerSocket, "espiao-app-1", Container("espiao-app-1|espiao|app||/var/run/docker.sock:/var/run/docker.sock|")),
        ["contêiner com docker.sock pelo outro caminho, só para ler"] =
            new(Serious, DockerSocket, "espiao-app-1", Container("espiao-app-1|espiao|app||/run/docker.sock:/tmp/d.sock:ro|")),
        ["outro serviço do painel com docker.sock"] =
            new(Serious, DockerSocket, "painel-agente-1", Container("painel-agente-1|painel|agente||/var/run/docker.sock:/var/run/docker.sock:ro|")),
        ["filtro de outro app com docker.sock"] =
            new(Serious, DockerSocket, "espiao-filtro-1", Container("espiao-filtro-1|espiao|filtro||/var/run/docker.sock:/var/run/docker.sock:ro|")),

        ["firewall desligado"] = new(Serious, Firewall, "", "rm /falso/estado/firewall-ligado"),
        ["porta a mais no firewall"] =
            new(Serious, Port, "3000", "echo 3000/tcp >> /falso/estado/firewall-regras; echo '0.0.0.0|3000|node|900' >> /falso/estado/portas"),
        ["porta publicada pelo Docker por fora do firewall"] = new(Serious, Port, "5432", PublishedPort("0.0.0.0")),
        ["porta publicada pelo Docker só em IPv6"] = new(Serious, Port, "5432", PublishedPort("[::]")),

        ["chave privada numa conta"] = new(Serious, PrivateKey, "ana", FileWithSecret("/home/ana/.ssh/id_ed25519")),
        ["chave privada na conta que publica"] = new(Serious, PrivateKey, "publicador", FileWithSecret("/home/publicador/.ssh/id_rsa")),
        ["chave privada na conta do root"] = new(Serious, PrivateKey, "root", FileWithSecret("/root/.ssh/id_ecdsa")),
        ["login do GitHub"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.config/gh/hosts.yml")),
        ["login do git"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.git-credentials")),
        ["login do agente"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.claude/.credentials.json")),

        ["reinício pendente"] = new(Warning, Restart, "", "touch /var/run/reboot-required"),
        ["correções automáticas desligadas"] = new(
            Warning,
            Updates,
            "",
            """
            sed -i '/Periodic/s/"1"/"0"/' /etc/apt/apt.conf.d/90servidor
            sed -i '/^unattended-upgrades\|^apt-daily/d' /falso/estado/unidades-ligadas
            """),
        ["cópia das 04:30 desligada"] = new(Warning, Backup, "juker", "sed -i '/^juker-copia/d' /falso/estado/unidades-ligadas"),
        ["versão nova do Docker esperando"] =
            new(Warning, DockerVersion, "", "echo '28.2.2-0ubuntu1~24.04.1 29.1.3-0ubuntu3~24.04.1' > /falso/estado/docker-pacote"),
        ["Ubuntu perto do fim do suporte"] =
            new(Warning, Ubuntu, "22.04", "sed -i 's/24\\.04\\.[0-9]*/22.04.5/g; s/24\\.04/22.04/g; s/Noble Numbat/Jammy Jellyfish/g; s/noble/jammy/g' /usr/lib/os-release"),
        ["pouco disco"] = new(Warning, Disk, "", "echo 9216 > /falso/estado/disco-livre"),
    };

    public static TheoryData<string> CaseNames => [.. Cases.Keys];

    [Theory]
    [InlineData("o de sempre", "true")]
    [InlineData("SSH em outra porta", "sed -i 's/^port 22$/port 2222/' /falso/estado/sshd; sed -i 's/|22|/|2222|/' /falso/estado/portas; sed -i 's|^22/|2222/|' /falso/estado/firewall-regras")]
    [InlineData("11 GB livres", "echo 11264 > /falso/estado/disco-livre")]
    [Trait("Spec", "SPEC-0059:UT-01")]
    public async Task Servidor_dentro_das_regras_tem_uma_linha_ok_por_item_e_sai_com_0(string server, string arrange)
    {
        var run = await CheckAsync(arrange);

        var lines = Lines(run);
        lines.Should().OnlyContain(line => line.Level == Ok, "o servidor está certo ({0}). Tela:\n{1}", server, run.Screen);
        foreach (var item in Items)
        {
            lines.Should().Contain(line => Matches(line.Text, item), "cada item tem a linha dele. Tela:\n{0}", run.Screen);
        }

        run.ExitCode.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    [Trait("Spec", "SPEC-0059:UT-01")]
    public async Task Cada_coisa_fora_da_regra_sai_no_nivel_dela_e_so_ela(string name)
    {
        var (level, item, detail, arrange) = Cases[name];

        var run = await CheckAsync(arrange);

        // Então a linha do item tem o nível e diz qual conta, contêiner ou porta
        var wrong = Lines(run).Where(line => line.Level is not Ok).ToList();
        wrong.Should().Contain(
            line => Matches(line.Text, item) && line.Text.Contains(detail, StringComparison.Ordinal), "{0}. Tela:\n{1}", name, run.Screen);

        // E nada além disso é acusado
        wrong.Should().OnlyContain(line => line.Level == level, "{0}. Tela:\n{1}", name, run.Screen);
        run.ExitCode.Should().Be(level is Serious ? 2 : 1, "é o pior nível que apareceu");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:UT-01")]
    public async Task Com_um_aviso_e_um_grave_vale_o_pior()
    {
        var run = await CheckAsync($"{Cases["pouco disco"].Arrange}\n{Cases["conta no grupo docker"].Arrange}");

        Lines(run).Select(line => line.Level).Distinct(StringComparer.Ordinal).Should().BeEquivalentTo(Ok, Warning, Serious);
        run.ExitCode.Should().Be(2);
    }

    // Cada caso confere também que o script só lê e não mostra nenhum segredo.
    private static async Task<FakeServerRun> CheckAsync(string arrange)
    {
        File.Exists(RepositoryPaths.Combine("deploy", "servidor", "conferir-servidor.sh"))
            .Should().BeTrue("quem confere o servidor é o deploy/servidor/conferir-servidor.sh");

        var run = await FakeServerRun.RunAsync(arrange, Script);

        run.Changed.Trim().Should().BeEmpty("ele só lê");
        run.Screen.Should().NotContain(Secret, "nenhum conteúdo de segredo aparece");
        return run;
    }

    private static List<(string Level, string Text)> Lines(FakeServerRun run)
    {
        var lines = new List<(string Level, string Text)>();
        foreach (var line in run.Output.Split('\n').Where(line => !string.IsNullOrWhiteSpace(line)))
        {
            var match = Line().Match(line);
            match.Success.Should().BeTrue("toda linha começa com ok, aviso ou grave, e esta não:\n{0}\nErros:\n{1}", line, run.Error);
            lines.Add((match.Groups["level"].Value, match.Groups["text"].Value));
        }

        lines.Should().NotBeEmpty("os erros foram:\n{0}", run.Error);
        return lines;
    }

    private static bool Matches(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.None, TimeSpan.FromSeconds(1));

    private static string Sshd(string right, string wrong) => $"sed -i 's/^{right}$/{wrong}/' /falso/estado/sshd";

    // O que o sudo -l mostra e a linha de onde isso vem.
    private static string SudoRule(string account, string rule) =>
        $"""
        echo '{rule}' > /falso/estado/sudo-{account}
        echo '{account} ALL={rule.Replace(" : ", ":", StringComparison.Ordinal)}' > /etc/sudoers.d/{account}
        """;

    private static string Container(string line) => $"echo '{line}' >> /falso/estado/conteineres";

    private static string PublishedPort(string address) =>
        $"""
        {Container($"espiao-banco-1|espiao|banco|||{address}:5432:5432")}
        echo '{address}|5432|docker-proxy|950' >> /falso/estado/portas
        """;

    private static string FileWithSecret(string path) =>
        $"install -D -m 600 /dev/stdin {path} <<< '{Secret}-que-nao-pode-aparecer'";

    [GeneratedRegex(@"^\W*(?<level>ok|aviso|grave)\b\W*(?<text>.*)$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Line();

    private sealed record Wrong(string Level, string Item, string Detail, string Arrange);
}
