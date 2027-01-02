using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O passo 7 do <c>preparar-servidor.sh</c>: os dois programas, quem assina e a chave que o GitHub usa.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class PublisherSetupTests
{
    private const string Script = "/codigo/deploy/servidor/preparar-servidor.sh";
    private const string KeyFile = "/home/publicador/.ssh/authorized_keys";

    // O que o passo 7 escreve.
    private const string Written =
        "ls -d /usr/local/bin/porteiro /usr/local/sbin/publicar-app /etc/apps/juker/* " + KeyFile + " /etc/sudoers.d/* 2> /dev/null || true";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0060:IT-04")]
    public async Task Passo_7_poe_os_programas_quem_assina_e_a_chave_do_GitHub_e_de_novo_nada_muda()
    {
        await using var server = await StartAsync();

        await PrepareAsync(server, Script, PublisherAnswers.All);

        // Então os dois programas são os do clone, do root, e qualquer conta os lê
        (await server.ShellAsync(
            "cmp /codigo/deploy/servidor/porteiro.sh /usr/local/bin/porteiro; cmp /codigo/deploy/servidor/publicar-app.sh /usr/local/sbin/publicar-app", Cancellation))
            .Should().BeEmpty();
        (await server.LinesAsync("stat -c '%U:%G %a' /usr/local/bin/porteiro /usr/local/sbin/publicar-app", Cancellation))
            .Should().HaveCount(2).And.OnlyContain(line => line == "root:root 755");

        // E o que se confia está escrito exatamente assim, e só o root muda
        (await server.LinesAsync("cat /etc/apps/juker/app.conf", Cancellation)).Where(IsSetting)
            .Should().BeEquivalentTo("repositorio=https://github.com/bar/juker.git", "imagem=ghcr.io/bar/juker");
        (await server.LinesAsync("cat /etc/apps/juker/assinantes", Cancellation)).Where(IsSetting)
            .Should().ContainSingle().Which.Should().StartWith($"publicar namespaces=\"git\" {KeyOf(PublisherAnswers.Signer)}");
        (await server.LinesAsync($"cat {KeyFile}", Cancellation)).Where(IsSetting)
            .Should().ContainSingle().Which.Should().StartWith($"restrict,command=\"/usr/local/bin/porteiro juker\" {KeyOf(PublisherAnswers.GitHub)}");
        (await server.LinesAsync("grep -rhw publicador /etc/sudoers /etc/sudoers.d 2> /dev/null || true", Cancellation)).Where(IsSetting)
            .Should().ContainSingle().Which.Should().MatchRegex(@"^publicador\s+ALL\s*=\s*\(root\)\s*NOPASSWD:\s*/usr/local/sbin/publicar-app$");
        foreach (var path in (string[])["/etc/apps", "/etc/apps/juker", "/etc/apps/juker/app.conf", "/etc/apps/juker/assinantes", KeyFile, "/etc/sudoers.d/*"])
        {
            (await server.LinesAsync($"find {path} -maxdepth 0 ! -user root -o -maxdepth 0 -perm /022", Cancellation)).Should().BeEmpty("{0} só o root muda", path);
        }

        // O sshd recusa a chave se a conta não consegue ler o arquivo
        await server.ShellAsync($"runuser -u publicador -- cat {KeyFile} > /dev/null", Cancellation);

        // Quando roda de novo, do clone ou de dentro, então nada muda
        var ready = await server.SnapshotAsync(Cancellation);
        await PrepareAsync(server, Script, PublisherAnswers.All);
        (await server.SnapshotAsync(Cancellation)).Should().Equal(ready);
        await PrepareAsync(server, "/srv/apps/juker/servidor/preparar-servidor.sh", PublisherAnswers.All);
        (await server.SnapshotAsync(Cancellation)).Should().Equal(ready);

        // Quando entra um segundo app, com outras chaves, então ele ganha a linha dele, e a do Juker continua igual
        var juker = await server.ShellAsync($"cat /etc/apps/juker/*; grep -F 'porteiro juker' {KeyFile}", Cancellation);
        var gitHub = $"{PublisherAnswers.RandomKey()} outro";
        await PrepareAsync(server, $"{Script} outro", PublisherAnswers.With(PublisherAnswers.Signer, gitHub, "bar/outro"));
        (await server.ShellAsync($"cat /etc/apps/juker/*; grep -F 'porteiro juker' {KeyFile}", Cancellation)).Should().Be(juker);
        (await server.LinesAsync("cat /etc/apps/outro/app.conf", Cancellation)).Should().Contain("imagem=ghcr.io/bar/outro");
        (await server.LinesAsync($"grep -F 'porteiro outro' {KeyFile}", Cancellation))
            .Should().ContainSingle().Which.Should().StartWith($"restrict,command=\"/usr/local/bin/porteiro outro\" {KeyOf(gitHub)}");
    }

    [Theory]
    [InlineData("o endereço inteiro", "https://github.com/bar/juker", null, null)]
    [InlineData("um repositório com comando", "bar/juker;id", null, null)]
    [InlineData("um repositório que sobe de pasta", "../juker", null, null)]
    [InlineData("nada no lugar de quem assina", null, "", null)]
    [InlineData("o começo de uma chave privada", null, "-----BEGIN PRIVATE-----", null)]
    [InlineData("quem assina com opções na frente", null, "cert-authority KEY", null)]
    [InlineData("uma chave de outro tipo", null, "ssh-rsa AAAAB3NzaC1yc2EAAAADAQABAAAAgQ== ana", null)]
    [InlineData("uma chave cortada", null, "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAA publicar", null)]
    [InlineData("a chave do GitHub com outro comando", null, null, "command=\"bash\" KEY")]
    [Trait("Spec", "SPEC-0060:IT-04")]
    public async Task Resposta_torta_no_passo_7_para_sem_abrir_a_porta(string what, string? repository, string? signer, string? gitHub)
    {
        await using var server = await StartAsync();
        var answers = PublisherAnswers.With(
            Filled(signer) ?? PublisherAnswers.Signer, Filled(gitHub) ?? PublisherAnswers.GitHub, repository ?? PublisherAnswers.Repository);

        var result = await server.RunAsync(Script, Cancellation, answers);

        // Então ele para e não deixa chave nem sudo para trás
        result.ExitCode.Should().Be(1, "a resposta foi {0}. Tela:\n{1}", what, result.Screen);
        result.Screen.Should().MatchRegex(@"(?i)passo 7\b");
        (await server.LinesAsync(Written, Cancellation)).Should().NotContain(KeyFile)
            .And.NotContain(path => path.StartsWith("/etc/sudoers.d/publica", StringComparison.Ordinal));

        static string? Filled(string? answer) => answer?.Replace("KEY", PublisherAnswers.RandomKey(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:IT-04")]
    public async Task Chave_solta_na_conta_que_publica_para_no_passo_7_e_a_de_outro_app_continua()
    {
        // Dado um servidor já preparado, com a linha de outro app, um comentário e uma linha vazia, então ele roda e os deixa. No
        // authorized_keys2, que o sshd também lê, só cabem os dois últimos.
        const string SecondFile = KeyFile + "2";
        const string NoKeys = "# nenhuma\n\n";
        await using var server = await StartAsync();
        await PrepareAsync(server, Script, PublisherAnswers.All);
        var others = $"# de outro app\n\nrestrict,command=\"/usr/local/bin/porteiro outro\" {PublisherAnswers.RandomKey()} outro\n";
        await WriteKeysAsync(KeyFile, others);
        await WriteKeysAsync(SecondFile, NoKeys);
        await PrepareAsync(server, Script, PublisherAnswers.All);
        (await server.ShellAsync($"cat {KeyFile}", Cancellation)).Should().StartWith(others).And.Contain(KeyOf(PublisherAnswers.GitHub));

        // Quando há uma chave sem a linha de restrições inteira, seja a do GitHub ou outra, então ela abriria um terminal nessa conta
        foreach (var (file, options, key) in ((string, string, string)[])[
            (KeyFile, "", KeyOf(PublisherAnswers.GitHub)),
            (KeyFile, "", PublisherAnswers.RandomKey()),
            (KeyFile, "command=\"/usr/local/bin/porteiro juker\" ", PublisherAnswers.RandomKey()),
            (KeyFile, "restrict,pty ", PublisherAnswers.RandomKey()),
            (SecondFile, "", PublisherAnswers.RandomKey()),
            (SecondFile, "restrict,command=\"/usr/local/bin/porteiro outro\" ", PublisherAnswers.RandomKey())])
        {
            await WriteKeysAsync(KeyFile, others);
            await WriteKeysAsync(file, $"{(file is KeyFile ? others : NoKeys)}{options}{key} ana\n");
            var before = await server.SnapshotAsync(Cancellation);

            var result = await server.RunAsync(Script, Cancellation, PublisherAnswers.All);

            // E ele para, diz em que arquivo tirar a linha, não mostra a chave inteira e não muda nada
            result.ExitCode.Should().Be(1, "em {0} a linha começa com '{1}'. Tela:\n{2}", file, options, result.Screen);
            result.Screen.Should().MatchRegex(@"(?i)passo 7\b").And.MatchRegex(@"(?i)\b(tire|apague|remova)\b").And.Contain(file)
                .And.NotContain(key.Split(' ')[1]);
            (await server.SnapshotAsync(Cancellation)).Should().Equal(before);
        }

        async Task WriteKeysAsync(string file, string lines) =>
            (await server.RunAsync($"cat > {file}", Cancellation, lines)).ExitCode.Should().Be(0);
    }

    private static string KeyOf(string line) => string.Join(' ', line.Split(' ')[..2]);

    private static bool IsSetting(string line) => !line.StartsWith('#');

    private static async Task<UbuntuServer> StartAsync()
    {
        foreach (var program in (string[])["porteiro.sh", "publicar-app.sh"])
        {
            File.Exists(RepositoryPaths.Combine("deploy", "servidor", program)).Should().BeTrue("o passo 7 instala o deploy/servidor/{0}", program);
        }

        return await UbuntuServer.StartAsync("em-uso", Cancellation);
    }

    private static async Task PrepareAsync(UbuntuServer server, string command, string answers)
    {
        var result = await server.RunAsync(command, Cancellation, answers);
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
    }
}
