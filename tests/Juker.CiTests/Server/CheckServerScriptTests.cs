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

    // Quem escolhe o nome do arquivo é a pessoa, e ele também pode contar algo: a tela só diz a conta.
    private const string KeyName = "github_deploy";

    // Montada no servidor de mentira: inteira aqui, pareceria uma chave de verdade.
    private const string OpenSshKey = $"-----BEGIN $(echo OPENSSH PRIVATE) KEY-----\n{Secret}\n-----END $(echo OPENSSH PRIVATE) KEY-----";

    private const string DockerLogin = $$"""{\n\t\"auths\": {\n\t\t\"registro.exemplo\": {\n\t\t\t\"auth\": \"{{Secret}}\"\n\t\t}\n\t}\n}""";
    private const string DockerWithoutLogin = """{\n\t\"auths\": {}\n}""";

    // A pasta da ana passa a ser um link: o que vem depois é o nome dela e para onde ele leva.
    private const string FolderIsLink = "l() { rm -rf /home/ana/$1; mkdir -p $2; ln -s $2 /home/ana/$1; }; l ";

    // Um arquivo que denuncia quem o abre: quem o abre para escrever espera até alguém abrir para ler, e então muda o
    // retrato do servidor.
    private const string Trap = "t() { mkfifo $1; (: > $1; echo \"$1\" > /falso/estado/aberto-pelo-link) > /dev/null 2>&1 & }; t ";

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

    private const string NoPassword = "\\n  PasswordAuthentication no";
    private const string NoRoot = "\\n  PermitRootLogin no";

    // Só algumas pessoas e alguns lugares, mas todos os que dá vontade de usar de amostra: quem olha só um deles não vê que o SSH está
    // aberto para os outros.
    private static readonly string[] Few =
    [
        "User root", "User ana,publicador,ubuntu", "Group root,sudo", "Host exemplo", "LocalPort 2200",
        "Address 192.0.2.0/24,198.51.100.0/24,203.0.113.0/24,10.0.0.0/8,127.0.0.0/8,2001:db8::/32",
    ];

    // Tudo o que um contêiner, uma porta ou uma conta estranhos mudam no servidor certo.
    private static readonly Dictionary<string, Wrong> Cases = new(StringComparer.Ordinal)
    {
        ["SSH aceita senha"] = new(Serious, SshPassword, "", Sshd("PasswordAuthentication yes")),
        ["SSH aceita senha pela pergunta do teclado"] =
            new(Serious, SshPassword, "", Sshd("KbdInteractiveAuthentication yes")),
        ["root entra por SSH"] = new(Serious, SshRoot, "", Sshd("PermitRootLogin yes")),
        ["root entra por SSH com chave"] = new(Serious, SshRoot, "", Sshd("PermitRootLogin prohibit-password")),

        ["SSH aceita senha de uma rede de dentro"] =
            new(Serious, SshPassword, "", MatchBlock("Address 10.0.0.0/8", "PasswordAuthentication yes")),
        ["root entra por SSH de uma rede de fora"] =
            new(Serious, SshRoot, "", MatchBlock("Address 198.51.100.0/24", "PermitRootLogin yes")),
        ["SSH aceita senha em IPv6"] =
            new(Serious, SshPassword, "", MatchBlock("Address ::/0", "PasswordAuthentication yes")),

        ["SSH aceita senha, menos do root"] =
            new(Serious, SshPassword, "", Sshd("PasswordAuthentication yes", $"User root{NoPassword}")),
        ["SSH aceita senha, menos de uma conta"] =
            new(Serious, SshPassword, "", Sshd("PasswordAuthentication yes", $"User ana{NoPassword}")),
        ["SSH aceita senha, menos de quem um bloco fecha"] =
            new(Serious, SshPassword, "", Sshd("PasswordAuthentication yes", [.. Few.Select(who => who + NoPassword)])),
        ["SSH aceita senha por um arquivo que vale antes"] =
            new(Serious, SshPassword, "", "echo 'PasswordAuthentication yes' > /etc/ssh/sshd_config.d/10-nuvem.conf"),
        ["root entra por SSH, menos de uma rede"] =
            new(Serious, SshRoot, "", Sshd("PermitRootLogin yes", $"Address 203.0.113.0/24{NoRoot}")),
        ["root entra por SSH, menos de outra rede"] =
            new(Serious, SshRoot, "", Sshd("PermitRootLogin yes", $"Address 198.51.100.0/24{NoRoot}")),
        ["root entra por SSH, menos de onde um bloco fecha"] =
            new(Serious, SshRoot, "", Sshd("PermitRootLogin yes", [.. Few.Select(who => who + NoRoot)])),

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

        ["porta do site também em UDP"] = new(Serious, Port, "443/udp", "ufw allow 443/udp"),
        ["porta a mais para metade da internet"] = new(Serious, Port, "3000", "ufw allow from 0.0.0.0/1 to any port 3000"),
        ["todas as portas para quem sai de uma"] = new(Serious, Port, "", "ufw allow from any port 1234 proto tcp"),

        ["chave privada numa conta"] = new(Serious, PrivateKey, "ana", FileWithSecret("/home/ana/.ssh/id_ed25519")),
        ["chave privada na conta que publica"] = new(Serious, PrivateKey, "publicador", FileWithSecret("/home/publicador/.ssh/id_rsa")),
        ["chave privada na conta do root"] = new(Serious, PrivateKey, "root", FileWithSecret("/root/.ssh/id_ecdsa")),
        ["chave privada com outro nome"] = new(Serious, PrivateKey, "ana", FileWithSecret($"/home/ana/.ssh/{KeyName}", OpenSshKey)),
        ["login do GitHub"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.config/gh/hosts.yml")),
        ["login do git"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.git-credentials")),
        ["login do agente"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.claude/.credentials.json")),
        ["login do git na outra pasta"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.config/git/credentials")),
        ["login do Docker"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.docker/config.json", DockerLogin)),
        ["login de outro agente"] = new(Serious, DeveloperLogin, "ana", FileWithSecret("/home/ana/.codex/auth.json")),

        ["reinício pendente"] = new(Warning, Restart, "", "touch /var/run/reboot-required"),
        ["correções automáticas desligadas"] = new(
            Warning,
            Updates,
            "",
            """
            sed -i '/Periodic/s/"1"/"0"/' /etc/apt/apt.conf.d/90servidor
            sed -i '/^unattended-upgrades\|^apt-daily/d' /falso/estado/unidades-ligadas
            """),
        ["correções desligadas só pela chave geral"] =
            new(Warning, Updates, "", "echo 'APT::Periodic::Enable \"0\";' > /etc/apt/apt.conf.d/99desligado"),
        ["programa das correções removido, com a configuração ligada"] =
            new(Warning, Updates, "", "pacote unattended-upgrades config-files"),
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
    [InlineData("SSH em outra porta", "sed -i 's/^Port 22$/Port 2222/' /etc/ssh/sshd_config; sed -i 's/|22|/|2222|/' /falso/estado/portas; sed -i 's|^22/|2222/|' /falso/estado/firewall-regras")]
    [InlineData("11 GB livres", "echo 11264 > /falso/estado/disco-livre")]
    [InlineData("SSH que o systemd só liga na primeira conexão, depois de um reinício", "rmdir /run/sshd")]
    [InlineData("chave geral das correções sem valor, que o Ubuntu entende como ligada", "sed -i '/Periodic::Enable/d' /etc/apt/apt.conf.d/90servidor")]
    [InlineData("pasta .ssh com o que não é chave privada", "touch /home/ana/.ssh/config /home/ana/.ssh/known_hosts.old; echo 'ssh-ed25519 AAAA ana@exemplo' > /home/ana/.ssh/github_deploy.pub")]
    [InlineData("Docker sem login nenhum", $"install -D /dev/stdin /home/ana/.docker/config.json <<< \"$(printf \"{DockerWithoutLogin}\")\"")]
    [InlineData("bloco Match que não abre nada", "printf 'Match Address 10.0.0.0/8\\n  X11Forwarding no\\n' > /etc/ssh/sshd_config.d/50-rede.conf")]
    [InlineData("senha fechada num arquivo que vale antes do que a abre", "echo 'PasswordAuthentication no' > /etc/ssh/sshd_config.d/10-nuvem.conf; sed -i 's/^PasswordAuthentication no$/PasswordAuthentication yes/' /etc/ssh/sshd_config")]
    [InlineData("pasta .ssh que é a do servidor, com a chave dele", $"{FolderIsLink}.ssh /etc/ssh; printf -- \"{OpenSshKey}\" > /etc/ssh/ssh_host_ed25519_key")]
    [InlineData("pasta .ssh que leva para uma que não é da conta", $"{FolderIsLink}.ssh /opt/outra; {Trap}/opt/outra/{KeyName}")]
    [InlineData("pasta .docker que é a de outra pessoa, com o login dela", $"{FolderIsLink}.docker /opt/outra; printf -- \"{DockerLogin}\" > /opt/outra/config.json")]
    [InlineData("pasta .docker que leva para uma que não é da conta", $"{FolderIsLink}.docker /opt/outra; {Trap}/opt/outra/config.json")]
    [InlineData("porta a mais para um endereço só", "ufw allow from 198.51.100.7 to any port 3000 proto tcp")]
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

    [Fact]
    [Trait("Spec", "SPEC-0059:UT-01")]
    public async Task Comando_sugerido_para_fechar_uma_porta_tem_o_protocolo_da_regra()
    {
        // Sem o /tcp, o ufw responde que a regra não existe, e a porta continua aberta
        var run = await CheckAsync(Cases["porta a mais no firewall"].Arrange);

        run.Output.Should().Contain("sudo ufw delete allow 3000/tcp");
    }

    [Theory]
    [InlineData("22,3000/tcp")]
    [InlineData("20:25/tcp")]
    [Trait("Spec", "SPEC-0059:UT-01")]
    public async Task Antes_de_mandar_apagar_a_regra_que_abre_o_SSH_manda_preparar_o_servidor(string ports)
    {
        // Dado um servidor em que só esta regra, que abre também outras portas, abre o SSH
        var run = await CheckAsync($"sed -i '/^22\\/tcp$/d' /falso/estado/firewall-regras; ufw allow {ports}");

        // Então a linha avisa antes do comando: quem só o copiasse ficaria do lado de fora
        var line = Lines(run).Should().ContainSingle(line => line.Level == Serious, "a tela mostrou:\n{0}", run.Screen).Subject.Text;
        var command = $"sudo ufw delete allow {ports}";
        line.Should().Contain(command);
        line[..line.IndexOf(command, StringComparison.Ordinal)].Should().Contain("preparar-servidor.sh").And.Contain("SSH");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:UT-01")]
    public async Task Regra_que_nao_abre_o_SSH_pode_ser_apagada_sem_aviso()
    {
        var run = await CheckAsync("ufw allow 3000/tcp");

        Lines(run).Should().ContainSingle(line => line.Level == Serious)
            .Which.Text.Should().Contain("sudo ufw delete allow 3000/tcp").And.NotContain("preparar-servidor.sh");
    }

    // Cada caso confere também que o script só lê e não mostra nenhum segredo.
    private static async Task<FakeServerRun> CheckAsync(string arrange)
    {
        File.Exists(RepositoryPaths.Combine("deploy", "servidor", "conferir-servidor.sh"))
            .Should().BeTrue("quem confere o servidor é o deploy/servidor/conferir-servidor.sh");

        var run = await FakeServerRun.RunAsync(arrange, Script);

        run.Changed.Trim().Should().BeEmpty("ele só lê");
        run.Screen.Should().NotContain(Secret, "nenhum conteúdo de segredo aparece").And.NotContain(KeyName);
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

    // Troca o valor que vale para todos e põe no fim os blocos Match, que só valem para quem eles dizem.
    private static string Sshd(string setting, params string[] blocks) =>
        $"""
        sed -i 's/^{setting.Split(' ')[0]} .*/{setting}/' /etc/ssh/sshd_config
        printf '{string.Concat(blocks.Select(block => $"Match {block}\n"))}' >> /etc/ssh/sshd_config
        """;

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

    private static string MatchBlock(string condition, string setting) =>
        $"printf 'Match {condition}\\n  {setting}\\n' > /etc/ssh/sshd_config.d/50-rede.conf";

    // O conteúdo passa pelo printf: aceita \n, \t e $(comando).
    private static string FileWithSecret(string path, string content = $"{Secret}-que-nao-pode-aparecer") =>
        $"install -D -m 600 /dev/stdin {path} <<< \"$(printf -- \"{content}\")\"";

    [GeneratedRegex(@"^\W*(?<level>ok|aviso|grave)\b\W*(?<text>.*)$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Line();

    private sealed record Wrong(string Level, string Item, string Detail, string Arrange);
}
