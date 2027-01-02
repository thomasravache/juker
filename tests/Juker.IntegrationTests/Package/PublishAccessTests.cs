using System.Runtime.Versioning;
using AwesomeAssertions;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>A chave que o GitHub guarda, num <c>sshd</c> de verdade, com a linha que o <c>preparar-servidor.sh</c> escreve.</summary>
[Trait("Category", "Integration")]
[Collection(PublishServerTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class PublishAccessTests(SharedPublishServer shared)
{
    private const int TestTimeoutMilliseconds = 600_000;
    private const string Situation = $"No ar: {SharedPublishServer.First}. Não há anterior.";

    // O que a pessoa dona do servidor escreveria à mão, sem pensar: a mesma chave, sem as restrições.
    private const string OpenLine = "sed -i -E 's/^restrict,command=\"[^\"]*\" //' /home/publicador/.ssh/authorized_keys";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private PublishServer Server => shared.Server;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-04")]
    public async Task Chave_do_GitHub_so_faz_os_tres_pedidos()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);

        // Os certos chegam ao publicar-app
        await shared.ShouldBeAsync(await SshAsync("situacao"), "situacao", 0, Situation, Cancellation);
        await shared.ShouldBeAsync(await SshAsync("voltar"), "voltar", 1, "Não há versão anterior.", Cancellation);
        await shared.ShouldBeAsync(await SshAsync("publicar v9.9.9"), "publicar v9.9.9", 1, "Essa versão não existe.", Cancellation);

        // Os outros, nem isso. O vazio é o de quem só quer entrar
        foreach (var request in (string[])
            [
                "", "id", "bash -i", "situacao; id", "publicar v1.0.0; touch /tmp/invadido", "publicar v1.0.0\ntouch /tmp/invadido",
                "publicar $(touch /tmp/invadido)", "scp -t /tmp", "sudo /usr/local/sbin/publicar-app juker situacao",
            ])
        {
            await shared.ShouldBeAsync(await SshAsync(request), request, 1, "Pedido recusado.", Cancellation);
        }

        (await Server.RunAsync("test -e /tmp/invadido", Cancellation)).ExitCode.Should().Be(1, "nada do pedido é executado");
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-04")]
    public async Task Terminal_tuneis_e_sftp_sao_recusados_e_so_por_causa_da_linha()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);

        // Dado que a mesma chave, sem as restrições, consegue tudo isto: a prova funciona
        await Server.ShellAsync("cp -p /home/publicador/.ssh/authorized_keys /tmp/linha", Cancellation);
        try
        {
            await Server.ShellAsync(OpenLine, Cancellation);
            (await ReachedAsync()).Should().BeEquivalentTo("terminal", "túnel -L", "túnel -R", "túnel -D", "túnel -W", "sftp", "outro comando");
        }
        finally
        {
            await Server.ShellAsync("cp -p /tmp/linha /home/publicador/.ssh/authorized_keys", CancellationToken.None);
        }

        // Então, com a linha que o preparar-servidor.sh escreveu, nada disso passa, e a situação continua a responder
        (await ReachedAsync()).Should().BeEmpty();
        await shared.ShouldBeAsync(await SshAsync("situacao"), "situacao", 0, Situation, Cancellation);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0060:IT-04")]
    public async Task Conta_que_publica_so_tem_esse_poder_e_o_conferir_servidor_concorda()
    {
        await shared.OnAirAsync(TestContext.Current.CancellationToken);

        // O sudo de verdade aceita a linha, e ela só tem um programa
        await Server.ShellAsync("visudo -c -q", Cancellation);
        foreach (var command in (string[])["id", "bash", "cat /srv/apps/juker/.env", "/usr/local/sbin/publicar-app-outro", "-u ana /usr/local/sbin/publicar-app juker situacao"])
        {
            (await Server.RunAsync($"runuser -u publicador -- sudo -n {command}", Cancellation)).ExitCode.Should().NotBe(0, "'sudo {0}' é recusado", command);
        }

        // Ela não muda a própria linha, nem os programas, nem quem assina
        foreach (var file in (string[])
            [
                "/home/publicador/.ssh/authorized_keys", "/etc/apps/juker/assinantes", "/etc/apps/juker/app.conf", "/usr/local/bin/porteiro",
                "/usr/local/sbin/publicar-app", "/etc/apps", "/etc/apps/juker",
            ])
        {
            (await Server.RunAsync($"test -e {file} && runuser -u publicador -- test ! -w {file}", Cancellation)).ExitCode.Should().Be(0, "{0} é do root", file);
        }

        // E o conferir-servidor.sh diz que o sudo está certo
        var check = await Server.RunAsync("/srv/apps/juker/servidor/conferir-servidor.sh", Cancellation);
        check.Output.Split('\n').Should().Contain(line => line.StartsWith("ok", StringComparison.Ordinal) && line.Contains("sudo", StringComparison.Ordinal), "a tela mostrou:\n{0}", check.Screen);
    }

    private Task<ScriptResult> SshAsync(string request) => Server.RunAsync(
        $"source /teste/publicacao true; trap - ERR; set +e; ssh \"${{do_ssh[@]}}\" {(request.Length is 0 ? "" : Quoted(request))} < /dev/null", Cancellation);

    private Task<string[]> ReachedAsync() => Server.LinesAsync("o_que_a_chave_alcanca", Cancellation);

    private static string Quoted(string text) => $"'{text.Replace("'", "'\\''", StringComparison.Ordinal)}'";
}
