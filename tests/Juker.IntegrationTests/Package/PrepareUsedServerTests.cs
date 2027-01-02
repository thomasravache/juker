using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>preparar-servidor.sh</c> num servidor que já tem firewall, pacotes, regras e sites do jeito de outra pessoa.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed partial class PrepareUsedServerTests
{
    private const string Script = "/codigo/deploy/servidor/preparar-servidor.sh";
    private const string Ready = "Pronto";
    private const string GoodPage = "sou o bom";

    // O servidor em uso atende o SSH na 2222; com isto, volta para a de sempre.
    private const string SshOn22 = "sed -i 's/^Port 2222$/Port 22/' /etc/ssh/sshd_config; sed -i 's/|2222|/|22|/' /falso/estado/portas";
    private const string CheckScript = "/codigo/deploy/servidor/conferir-servidor.sh";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("deny 22")]
    [InlineData("reject 1:1024/tcp")]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Regra_antiga_que_fecha_o_SSH_nunca_deixa_a_pessoa_do_lado_de_fora(string rule)
    {
        // Dado o firewall desligado, com uma regra antiga, que vale antes das que vierem depois dela
        await using var server = await UsedServerAsync($"{SshOn22}; ufw {rule}");
        var start = await server.SnapshotAsync(Cancellation);

        var result = await server.RunAsync(Script, Cancellation, PublisherAnswers.All);

        // Então ou o SSH continua a atender, ou nada mudou e ele diz qual é a regra
        if (result.ExitCode == 0)
        {
            (await server.ShellAsync("passa 22", Cancellation)).Should().Be("sim", "a tela mostrou:\n{0}", result.Screen);
            return;
        }

        result.ExitCode.Should().Be(1);
        result.Screen.Should().Contain(rule).And.NotContain(Ready);
        (await server.SnapshotAsync(Cancellation)).Should().Equal(start);
    }

    [Theory]
    [InlineData("firewall ligado", "ufw --force enable")]
    [InlineData("firewall desligado", "true")]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Regra_que_limita_as_tentativas_no_SSH_continua_a_limitar(string firewall, string arrange)
    {
        // Dado um SSH que o firewall já protege de quem tenta muitas senhas seguidas
        await using var server = await UsedServerAsync($"{SshOn22}; ufw limit 22/tcp; {arrange}");

        await PrepareAsync(server);

        // Então a regra não vira um allow, que tiraria essa proteção
        (await server.LinesAsync("ufw show added | grep -w 22/tcp", Cancellation)).Should().Equal(["ufw limit 22/tcp"], firewall);

        // E o SSH e o site atendem, com o firewall ligado
        (await server.ShellAsync("ufw status verbose", Cancellation)).Should().Contain("Status: active").And.Contain("Default: deny (incoming)");
        (await server.ShellAsync("passa 22; passa 80; passa 443", Cancellation)).Should().Be("sim\nsim\nsim");
    }

    [Theory]
    [InlineData(22, "limit 22")]
    [InlineData(22, "allow 22")]
    [InlineData(22, "allow 22/tcp")]
    [InlineData(22, "allow OpenSSH")]
    [InlineData(2222, "allow 2222")]
    [InlineData(2222, "limit 2222/tcp")]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Regra_que_so_abre_o_SSH_nao_ganha_outra_igual(int sshPort, string rule)
    {
        await using var server = await UsedServerAsync($"{SshOn(sshPort)}; ufw {rule}; ufw --force enable");

        await PrepareAsync(server);

        (await server.LinesAsync("ufw show added | grep ^ufw", Cancellation)).Should().Equal($"ufw {rule}", "ufw allow 80/tcp", "ufw allow 443/tcp");
        (await server.ShellAsync($"passa {sshPort}", Cancellation)).Should().Be("sim");
    }

    [Theory]
    [InlineData(22, "allow 22,3000/tcp", "ufw --force enable")]
    [InlineData(22, "allow 20:25/tcp", "ufw --force enable")]
    [InlineData(22, "allow 1:65535/tcp", "ufw --force enable")]
    [InlineData(2222, "allow 2222,3000/tcp", "ufw --force enable")]
    [InlineData(22, "allow 22,3000/tcp", "true")]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Apagar_a_regra_que_o_conferir_manda_apagar_nao_fecha_o_SSH(int sshPort, string rule, string firewall)
    {
        // Dado um SSH aberto por uma regra que abre também outras portas
        await using var server = await UsedServerAsync($"{SshOn(sshPort)}; ufw {rule}; {firewall}");
        await PrepareAsync(server);

        // Quando a pessoa roda, na ordem, os comandos do firewall que a linha das portas a mais mostra
        var check = await server.RunAsync(CheckScript, Cancellation);
        var advice = FirewallCommand().Matches(check.Output).Select(match => match.Groups["command"].Value).ToList();
        advice.Should().Contain($"ufw delete {rule}", "a regra abre portas a mais. Tela:\n{0}", check.Screen);
        foreach (var command in advice)
        {
            await server.ShellAsync(command, Cancellation);
        }

        // Então a porta a mais fecha, e o SSH continua aberto para qualquer endereço
        (await server.ShellAsync($"ufw status | head -1; passa 3000; passa {sshPort}", Cancellation)).Should().Be(
            "Status: active\nnao\nsim", "as regras que sobraram são estas:\n{0}", await server.ShellAsync("ufw show added", Cancellation));
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Firewall_ligado_mas_aberto_por_padrao_mostra_o_que_vai_fechar_e_passa_a_negar()
    {
        // Dado um firewall que só parece ligado: o que não tem regra entra, como a 3000
        await using var server = await UsedServerAsync("ufw allow 2222/tcp; ufw default allow incoming; ufw --force enable");

        var refused = await server.RunAsync(Script, Cancellation, "sim\n");
        refused.Output.Should().MatchRegex(@"(?<!\d)3000(?!\d)", "a 3000 está aberta hoje e vai fechar");

        await PrepareAsync(server);
        (await server.ShellAsync("ufw status verbose", Cancellation)).Should().Contain("Status: active").And.Contain("Default: deny (incoming)");
        (await server.ShellAsync("passa 3000; passa 2222", Cancellation)).Should().Be("nao\nsim");
    }

    [Theory]
    [InlineData("unattended-upgrades")]
    [InlineData("ufw")]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Pacote_removido_que_so_deixou_a_configuracao_e_instalado_de_novo(string package)
    {
        // Dado um pacote que o dpkg ainda conhece, sem os programas dele
        await using var server = await UsedServerAsync($"pacote {package} config-files; dpkg -s {package} > /dev/null");

        await PrepareAsync(server);

        (await server.ShellAsync($"dpkg-query -W -f '${{db:Status-Status}}' {package}", Cancellation)).Should().Be("installed");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Site_quebrado_de_um_app_nao_derruba_a_entrada_quando_entra_outro()
    {
        // Dado a entrada no ar com um site bom, num servidor com dois apps
        await using var server = await UsedServerAsync("true");
        await PrepareAsync(server);
        await PrepareAsync(server, $"{Script} outro");
        await server.ShellAsync(
            $$"""
            cd /srv/apps/entrada
            printf 'http://bom.exemplo {\n\trespond "{{GoodPage}}"\n}\n' > sites/bom.caddy
            docker compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile
            """,
            Cancellation);
        (await GoodSiteAsync(server)).Should().Contain(GoodPage, "a prova precisa funcionar antes");

        // E um arquivo que o outro app deixou pela metade, e que a entrada ainda não leu
        await server.ShellAsync("printf 'http://outro.exemplo {\\n\\tdiretiva_que_nao_existe\\n}\\n' > /srv/apps/entrada/sites/outro.caddy", Cancellation);
        var start = EntryOf(await server.SnapshotAsync(Cancellation));

        // Quando um terceiro app entra
        var result = await server.RunAsync($"{Script} terceiro", Cancellation, PublisherAnswers.All);

        // Então ele para e diz qual é o problema
        result.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", result.Screen);
        result.Screen.Should().MatchRegex("outro\\.caddy|diretiva_que_nao_existe").And.NotContain(Ready);

        // E a entrada é a mesma, com os mesmos arquivos, e o site bom responde
        EntryOf(await server.SnapshotAsync(Cancellation)).Should().Equal(start, "nem os arquivos nem o processo dela mudaram");
        (await GoodSiteAsync(server)).Should().Contain(GoodPage);

        static string[] EntryOf(string[] snapshot) =>
            [.. snapshot.Where(line => line.Contains("/srv/apps/entrada", StringComparison.Ordinal) || line.Contains("/falso/estado/entrada-", StringComparison.Ordinal))];
    }

    [Theory]
    [InlineData("criar")]
    [InlineData("subir")]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Docker_27_que_nao_consegue_criar_a_rede_diz_para_atualizar_o_Docker(string failure)
    {
        await using var server = await UsedServerAsync($"echo 27.5.1 > /falso/estado/docker-versao; echo {failure} > /falso/estado/rede-quebrada");

        var result = await server.RunAsync(Script, Cancellation, PublisherAnswers.All);

        result.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", result.Screen);
        result.Screen.Should().MatchRegex(@"(?i)passo 6\b").And.MatchRegex("(?i)atualiz[^\n]*docker|docker[^\n]*atualiz");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task SSH_liberado_so_para_um_endereco_e_avisado_antes_de_abrir_para_todos()
    {
        await using var server = await UsedServerAsync("ufw allow from 198.51.100.7 to any port 2222 proto tcp; ufw --force enable");

        var refused = await server.RunAsync(Script, Cancellation, "sim\n");

        refused.Output.Should().MatchRegex("(?i)SSH[^\n]*qualquer endereço", "hoje só um endereço entra");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Porta_80_ocupada_so_por_dentro_tambem_para_antes_de_mudar_algo()
    {
        // A entrada atende em todos os endereços, e o 127.0.0.1 é um deles
        await using var server = await UsedServerAsync("echo '127.0.0.1|80|nginx|901' >> /falso/estado/portas");

        await ShouldRefuseAsync(server, @"(?i)passo 6\b", @"(?<!\d)80(?!\d)", "nginx");
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Lista_de_pacotes_presa_por_outra_atualizacao_e_esperada()
    {
        // Dado um Ubuntu recém-criado, que ainda faz a primeira atualização: as duas primeiras tentativas falham
        await using var server = await UbuntuServer.StartAsync("limpo", Cancellation);
        await server.ShellAsync("echo 2 > /falso/estado/lista-travada", Cancellation);

        await PrepareAsync(server);

        (await server.ShellAsync("dpkg-query -W -f '${db:Status-Status}' ufw", Cancellation)).Should().Be("installed");
    }

    [Theory]
    [InlineData("iptables-persistent")]
    [InlineData("netfilter-persistent")]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Outro_firewall_no_lugar_do_ufw_para_antes_de_mudar_algo(string package)
    {
        // Instalar o ufw removeria esse pacote, e com ele as regras de quem cuida do servidor
        await using var server = await UsedServerAsync($"pacote ufw ausente; pacote {package} installed");

        await ShouldRefuseAsync(server, package);
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Firewall_que_nao_cuida_do_IPv6_para_antes_de_mudar_algo()
    {
        // Ligado assim, ele fecharia só metade: em IPv6, tudo continuaria aberto
        await using var server = await UsedServerAsync("sed -i 's/^IPV6=yes$/IPV6=no/' /etc/default/ufw");

        await ShouldRefuseAsync(server, "IPV6", "/etc/default/ufw");
    }

    private static string SshOn(int port) => port is 22 ? SshOn22 : "true";

    [GeneratedRegex(@"sudo (?<command>ufw [^.;]+)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FirewallCommand();

    private static async Task<UbuntuServer> UsedServerAsync(string arrange)
    {
        var server = await UbuntuServer.StartAsync("em-uso", Cancellation);
        try
        {
            await server.ShellAsync(arrange, Cancellation);
            return server;
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    private static async Task PrepareAsync(UbuntuServer server, string command = Script)
    {
        var result = await server.RunAsync(command, Cancellation, PublisherAnswers.All);
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
    }

    // Recusa com tudo isto na tela e deixa o servidor como estava, mesmo com a resposta certa.
    private static async Task ShouldRefuseAsync(UbuntuServer server, params string[] texts)
    {
        var start = await server.SnapshotAsync(Cancellation);

        var result = await server.RunAsync(Script, Cancellation, PublisherAnswers.All);

        result.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", result.Screen);
        foreach (var text in texts)
        {
            result.Screen.Should().MatchRegex(text);
        }

        (await server.SnapshotAsync(Cancellation)).Should().Equal(start);
    }

    private static Task<string> GoodSiteAsync(UbuntuServer server) => server.ShellAsync(
        "exec 3<> /dev/tcp/127.0.0.1/80; printf 'GET / HTTP/1.0\\r\\nHost: bom.exemplo\\r\\n\\r\\n' >&3; cat <&3", Cancellation);
}
