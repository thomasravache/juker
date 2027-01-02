using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>preparar-servidor.sh</c> num Ubuntu de mentira, limpo ou com outro app no ar.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class PrepareServerTests
{
    private const string Script = "/codigo/deploy/servidor/preparar-servidor.sh";
    private const string InstalledScript = "/srv/apps/juker/servidor/preparar-servidor.sh";
    private const string NothingChanged = "Nada foi mudado.";
    private const string OwnerAndMode = "root:sudo 750";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Servidor_limpo_recebe_os_sete_passos_e_a_entrada_sobe_sem_nenhum_site()
    {
        // Dado um Ubuntu sem Docker e sem firewall
        await using var server = await StartAsync("limpo");

        // Quando a resposta é PREPARAR
        await PrepareAsync(server);

        // 1. Então o Docker e o Compose estão instalados
        (await server.LinesAsync("cat /falso/estado/pacotes", Cancellation)).Should().Contain(["ufw", "unattended-upgrades"])
            .And.Contain(package => package == "docker.io" || package == "docker-ce");
        await server.ShellAsync("docker compose version", Cancellation);

        // 2. E a conta que publica não tem senha nem Docker, e do sudo só tem o que o passo 7 dá
        (await server.ShellAsync("passwd -S publicador", Cancellation)).Split(' ')[1].Should().Be("L", "ela só entra por chave");
        (await server.ShellAsync("id -nG publicador", Cancellation)).Split(' ').Should().NotContain(["sudo", "docker", "adm", "root"]);
        (await server.LinesAsync("grep -rhsv '^#' /etc/sudoers /etc/sudoers.d | grep -w publicador || true", Cancellation))
            .Should().ContainSingle().Which.Should().EndWith("/usr/local/sbin/publicar-app");

        // 3. E as pastas são do root, e o grupo sudo só lê
        (await server.LinesAsync("stat -c '%U:%G %a' /srv/apps /srv/apps/juker /srv/apps/entrada", Cancellation))
            .Should().HaveCount(3).And.OnlyContain(folder => folder == OwnerAndMode);
        await server.ShellAsync("runuser -u ana -- cat /srv/apps/juker/compose.yaml /srv/apps/entrada/Caddyfile", Cancellation);
        foreach (var refused in (string[])
            [
                "runuser -u ana -- touch /srv/apps/juker/novo", "runuser -u ana -- test -w /srv/apps/juker/compose.yaml",
                "runuser -u publicador -- ls /srv/apps",
            ])
        {
            (await server.RunAsync(refused, Cancellation)).ExitCode.Should().NotBe(0, "'{0}' é recusado", refused);
        }

        // E a do Juker tem os arquivos do clone
        (await server.ShellAsync("diff -r /codigo/deploy /srv/apps/juker", Cancellation)).Should().BeEmpty();
        await server.ShellAsync("test -x /srv/apps/juker/atualizar.sh && test -x /srv/apps/juker/servidor/copia-diaria.sh", Cancellation);

        // 4. E o firewall só ligou depois de liberar as três portas, e nenhuma outra
        await ShouldHaveFirewallAsync(server, sshPort: 22);

        // 5. E as correções são automáticas, com reinício às 07:00 de Brasília
        var apt = await server.LinesAsync("apt-config dump", Cancellation);
        apt.Should().Contain(
        [
            "APT::Periodic::Update-Package-Lists \"1\";", "APT::Periodic::Unattended-Upgrade \"1\";",
            "Unattended-Upgrade::Automatic-Reboot \"true\";", "Unattended-Upgrade::Automatic-Reboot-Time \"07:00\";",
        ]);
        (await server.ShellAsync("readlink /etc/localtime", Cancellation)).Should().EndWith("zoneinfo/America/Sao_Paulo");
        await ShouldHaveBackupTimerAsync(server, "juker");

        // 6. E a rede do Juker não sai para a internet, e o Caddy comum está no ar sem nenhum site
        (await server.ShellAsync("cat /falso/estado/redes/entrada-juker", Cancellation)).Should().StartWith("nao|sim|", "sem saída e com IPv6");
        (await server.LinesAsync("cut -d'|' -f1 /falso/estado/conteineres", Cancellation)).Should().Equal("entrada-caddy-1");
        (await server.ShellAsync("find /srv/apps/entrada -path '*/sites/*' -name '*.caddy'", Cancellation)).Should().BeEmpty();
        (await server.ShellAsync("diff /codigo/deploy/geral.caddy /srv/apps/entrada/geral.caddy", Cancellation)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Com_outra_resposta_ele_mostra_a_porta_que_vai_fechar_e_nada_muda()
    {
        // Dado um servidor com um app no ar, o SSH na 2222 e a porta 3000 aberta
        await using var server = await StartAsync("em-uso");
        var start = await server.SnapshotAsync(Cancellation);

        // Quando a resposta é outra
        var refused = await server.RunAsync(Script, Cancellation, "sim\n");

        // Então ele já mostrou a porta que vai fechar, e nada mudou
        refused.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", refused.Screen);
        refused.Screen.Should().Contain(NothingChanged);
        refused.Output.Should().MatchRegex(@"(?<!\d)3000(?!\d)", "a 3000 está aberta hoje e vai fechar");
        refused.Output.Should().NotMatchRegex(@"(?<!\d)8080(?!\d)", "a 8080 só atende o próprio servidor")
            .And.NotMatchRegex(@"(?<!\d)5432(?!\d)", "a do Docker passa por fora do firewall e não fecha");
        (await server.SnapshotAsync(Cancellation)).Should().Equal(start);
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Servidor_em_uso_continua_no_ar_e_cada_vez_so_troca_o_que_e_novo()
    {
        // Dado um servidor com um app no ar e o SSH na 2222
        await using var server = await StartAsync("em-uso");

        // Quando a resposta é PREPARAR, então os passos são feitos, com a porta do SSH que está em uso
        await PrepareAsync(server);
        await ShouldHaveFirewallAsync(server, sshPort: 2222);
        await ShouldHaveBackupTimerAsync(server, "juker");
        await ShouldNotHaveTouchedTheExampleAsync(server);

        // Quando roda de novo, do clone ou da pasta do servidor, então nada muda
        var ready = await server.SnapshotAsync(Cancellation);
        await PrepareAsync(server);
        (await server.SnapshotAsync(Cancellation)).Should().Equal(ready);
        await PrepareAsync(server, InstalledScript);
        (await server.SnapshotAsync(Cancellation)).Should().Equal(ready);

        // Quando o clone traz uma entrada mais nova, então só ela é trocada e recarregada, e ele diz qual arquivo
        await File.AppendAllTextAsync(Path.Combine(server.Clone, "entrada", "Caddyfile"), "\n# mais nova\n", Cancellation);
        var newer = await PrepareAsync(server);
        newer.Output.Should().Contain("Caddyfile");
        (await server.ShellAsync("diff /codigo/deploy/entrada/Caddyfile /srv/apps/entrada/Caddyfile", Cancellation)).Should().BeEmpty();
        (await server.ShellAsync("sha256sum < /srv/apps/entrada/Caddyfile | diff - /falso/estado/entrada-caddyfile", Cancellation))
            .Should().BeEmpty("o Caddy no ar precisa usar o arquivo novo");
        var updated = await server.SnapshotAsync(Cancellation);
        ChangedPaths(ready, updated).Should().OnlyContain(
            path => path.StartsWith("/srv/apps/entrada", StringComparison.Ordinal) || path.StartsWith("/falso/estado/entrada-", StringComparison.Ordinal));
        await ShouldNotHaveTouchedTheExampleAsync(server);

        // Quando é para um segundo app
        await PrepareAsync(server, $"{Script} outro");

        // Então ele ganha pasta vazia, rede e horário da cópia
        (await server.ShellAsync("stat -c '%U:%G %a' /srv/apps/outro; ls -A /srv/apps/outro", Cancellation)).Should().Be(OwnerAndMode);
        (await server.ShellAsync("cat /falso/estado/redes/entrada-outro", Cancellation)).Should().StartWith("nao|sim|");
        await ShouldHaveBackupTimerAsync(server, "outro");

        // E o que já estava lá continua igual: nada do que o retrato de antes tinha do Juker saiu ou mudou
        var second = await server.SnapshotAsync(Cancellation);
        updated.Where(IsOfJuker).Should().BeSubsetOf(second);
        second.Where(IsOfJuker).Should().BeSubsetOf(updated);
        await ShouldNotHaveTouchedTheExampleAsync(server);

        // E o Compose só foi chamado para a entrada
        (await server.LinesAsync("cut -d'|' -f1 /falso/estado/compose-chamadas", Cancellation)).Should().OnlyContain(folder => folder == "/srv/apps/entrada");

        static bool IsOfJuker(string line) =>
            line.Contains("/srv/apps/juker", StringComparison.Ordinal) || line.Contains("juker-copia", StringComparison.Ordinal)
            || line.Contains("/redes/entrada-juker", StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Docker_antigo_para_no_passo_1_sem_mudar_nada()
    {
        await using var server = await StartAsync("em-uso");
        await server.ShellAsync("echo 26.1.3 > /falso/estado/docker-versao", Cancellation);
        var start = await server.SnapshotAsync(Cancellation);

        var result = await server.RunAsync(Script, Cancellation, PublisherAnswers.All);

        result.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", result.Screen);
        result.Screen.Should().MatchRegex(@"(?i)passo 1\b").And.Contain("26").And.Contain("27");
        (await server.SnapshotAsync(Cancellation)).Should().Equal(start);
    }

    [Fact]
    [Trait("Spec", "SPEC-0059:IT-01")]
    public async Task Porta_80_de_outro_programa_para_no_passo_6_e_diz_qual()
    {
        await using var server = await StartAsync("em-uso");
        await server.ShellAsync("echo '0.0.0.0|80|nginx|901' >> /falso/estado/portas", Cancellation);

        var result = await server.RunAsync(Script, Cancellation, PublisherAnswers.All);

        result.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", result.Screen);
        result.Screen.Should().MatchRegex(@"(?i)passo 6\b").And.MatchRegex(@"(?<!\d)80(?!\d)").And.Contain("nginx");
        (await server.LinesAsync("cut -d'|' -f1 /falso/estado/conteineres", Cancellation)).Should().NotContain("entrada-caddy-1");
        await ShouldNotHaveTouchedTheExampleAsync(server);
    }

    private static async Task<UbuntuServer> StartAsync(string world)
    {
        File.Exists(RepositoryPaths.Combine("deploy", "servidor", "preparar-servidor.sh"))
            .Should().BeTrue("quem prepara o servidor é o deploy/servidor/preparar-servidor.sh");
        return await UbuntuServer.StartAsync(world, Cancellation);
    }

    private static async Task<ScriptResult> PrepareAsync(UbuntuServer server, string command = Script)
    {
        var result = await server.RunAsync(command, Cancellation, PublisherAnswers.All);
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        return result;
    }

    private static async Task ShouldHaveFirewallAsync(UbuntuServer server, int sshPort)
    {
        (await server.LinesAsync("sed 's|/tcp$||' /falso/estado/firewall-regras", Cancellation)).Should().BeEquivalentTo($"{sshPort}", "80", "443");
        await server.ShellAsync("test -e /falso/estado/firewall-ligado", Cancellation);

        // Ligar antes de liberar a porta do SSH deixaria a pessoa do lado de fora
        var calls = await server.LinesAsync("grep -E '^ufw .*(allow|limit|enable)' /falso/estado/chamadas", Cancellation);
        calls[^1].Should().Contain("enable");
        calls[..^1].Should().NotContain(call => call.Contains("enable", StringComparison.Ordinal));
    }

    private static async Task ShouldHaveBackupTimerAsync(UbuntuServer server, string app)
    {
        (await server.LinesAsync("cat /falso/estado/unidades-ligadas", Cancellation)).Should().Contain($"{app}-copia.timer");
        (await server.RunAsync($"grep -qx '{app}-copia.timer' /falso/estado/so-no-proximo-reinicio", Cancellation))
            .ExitCode.Should().NotBe(0, "o horário vale já, sem esperar o servidor reiniciar");
        (await server.ShellAsync($"cat /etc/systemd/system/{app}-copia.timer", Cancellation)).Should().MatchRegex(@"(?m)^OnCalendar=.*\b0?4:30");

        // Sem o servidor/copia-diaria.sh do app, ele não faz nada e não falha
        var script = $"/srv/apps/{app}/servidor/copia-diaria.sh";
        var proof = $"/tmp/prova-{app}";
        await server.ShellAsync($"[ ! -e {script} ] || mv {script} /tmp/guardada", Cancellation);
        await server.ShellAsync($"rodar-unidade {app}-copia.service && test ! -e {proof}", Cancellation);

        // Com ele, roda como root
        await server.ShellAsync(
            $$"""
            mkdir -p {{Path.GetDirectoryName(script)}}
            printf '#!/usr/bin/env bash\nid -un > {{proof}}\n' > {{script}} && chmod 755 {{script}}
            rodar-unidade {{app}}-copia.service
            rm {{script}}
            if [ -e /tmp/guardada ]; then mv /tmp/guardada {{script}}; else rmdir {{Path.GetDirectoryName(script)}}; fi
            """,
            Cancellation);
        (await server.ShellAsync($"cat {proof}", Cancellation)).Should().Be("root");
    }

    private static async Task ShouldNotHaveTouchedTheExampleAsync(UbuntuServer server)
    {
        // É o mesmo processo, e a página responde
        await server.ShellAsync("kill -0 \"$(cat /falso/estado/exemplo-processo)\"", Cancellation);
        (await server.ShellAsync("exec 3<> /dev/tcp/127.0.0.1/8080; cat <&3", Cancellation)).Should().Contain("pagina do exemplo");

        // E tudo o que o Docker mudou foi em redes
        (await server.LinesAsync("cat /falso/estado/docker-mudou 2> /dev/null || true", Cancellation))
            .Should().OnlyContain(change => change.StartsWith("POST /networks/", StringComparison.Ordinal));
        (await server.LinesAsync("grep -E '^systemctl .*(restart|stop) .*docker|^systemctl .*(reboot|poweroff)' /falso/estado/chamadas || true", Cancellation))
            .Should().BeEmpty();
    }

    // O retrato tem uma linha por caminho com o dono e outra com o conteúdo.
    private static IEnumerable<string> ChangedPaths(string[] before, string[] after) =>
        before.Except(after, StringComparer.Ordinal).Concat(after.Except(before, StringComparer.Ordinal))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries).First(part => part.StartsWith('/')))
            .Distinct(StringComparer.Ordinal);
}
