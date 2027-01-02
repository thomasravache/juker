using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>
/// Os dublês desta pasta, provados sem o <c>publicar</c>: um GitHub de mentira que aceita o que o de verdade recusa esconderia o defeito.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FakeGitHubTests
{
    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Qualquer_um_le_o_repositorio_e_so_a_conta_do_app_escreve()
    {
        await using var github = await FakeGitHubServer.StartAsync();
        await github.CommitAsync("feat: começo", ("README.md", "oi\n"));
        await github.PushAsync();

        (await CloneAndPushAsync(github, token: null)).Should().NotBe(0, "sem senha ninguém escreve");
        (await CloneAndPushAsync(github, github.TokenOf(FakeGitHubServer.OtherAccount))).Should().NotBe(0, "a outra conta não escreve");
        (await CloneAndPushAsync(github, "inventada")).Should().NotBe(0, "senha errada não escreve");
        (await github.TagsAsync()).Should().BeEmpty();

        (await CloneAndPushAsync(github, github.TokenOf(FakeGitHubServer.Account))).Should().Be(0);
        (await github.TagsAsync()).Should().Equal("teste");
        github.Records("envios.jsonl").Should().ContainSingle()
            .Which.GetProperty("conta").GetString().Should().Be(FakeGitHubServer.Account);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Registro_pede_passe_e_so_o_da_a_todos_quando_a_imagem_e_aberta()
    {
        await using var github = await FakeGitHubServer.StartAsync();
        github.PublishImage("abc");
        var image = $"{github.Address}/v2/{FakeGitHubServer.Repository}/manifests/abc";

        (await CurlAsync(image)).Should().Contain(" 401 ").And.Contain("Bearer realm=");
        (await CurlAsync($"{github.Address}/token?scope=x")).Should().Contain("passe-do-registro");
        (await CurlAsync(image, "Authorization: Bearer passe-do-registro")).Should().Contain(FakeGitHubServer.DigestOf("abc"));

        github.Edit(state => state["registro_fechado"] = true);
        (await CurlAsync($"{github.Address}/token?scope=x")).Should().Contain(" 403 ").And.NotContain("passe-do-registro");
        (await CurlAsync($"{github.Address}/token?scope=x", $"Authorization: Bearer {github.TokenOf(FakeGitHubServer.Account)}"))
            .Should().Contain("passe-do-registro", "com a conta ela abre, e é isso que enganaria quem só testa com ela");
    }

    [Theory]
    [InlineData("--repo dona/juker", true)]
    [InlineData("--repo dona/juker --signer-workflow dona/juker/.github/workflows/ci.yml", true)]
    [InlineData("--repo dona/juker --signer-workflow dona/juker/.github/workflows/ci.yml --source-ref refs/heads/main", false)]
    [InlineData("--repo dona/juker --cert-identity https://github.com/dona/juker/.github/workflows/ci.yml@refs/heads/main", false)]
    [InlineData("--repo dona/juker --signer-workflow dona/juker/.github/workflows/outro.yml", false)]
    [InlineData("--repo dona/juker --source-digest 0000000000000000000000000000000000000000", false)]
    [InlineData("--repo outra/juker", false)]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Atestado_de_outro_ramo_so_e_recusado_por_quem_pede_o_ramo(string options, bool accepted)
    {
        // Dada uma imagem atestada pelo ci.yml de outro ramo
        await using var github = await FakeGitHubServer.StartAsync();
        github.AddProgram("gh", "gh");
        github.Attest(FakeGitHubServer.DigestOf("abc"), "1111111111111111111111111111111111111111", reference: "refs/heads/outro");

        var result = await ProcessRunner.RunAsync(
            Path.Combine(github.Folder, "programas", "gh"),
            ["attestation", "verify", $"oci://{github.Image}@{FakeGitHubServer.DigestOf("abc")}", .. options.Split(' ')],
            TestContext.Current.CancellationToken,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["GH_TOKEN"] = github.TokenOf(FakeGitHubServer.Account) });

        result.ExitCode.Should().Be(accepted ? 0 : 1, result.Output);
    }

    [Theory]
    [InlineData("self-hosted", "--source-ref refs/heads/main", true)]
    [InlineData("self-hosted", "--source-ref refs/heads/main --deny-self-hosted-runners", false)]
    [InlineData("self-hosted", "--source-ref refs/heads/main --deny-self-hosted-runners=false", true)]
    [InlineData("github-hosted", "--source-ref refs/heads/main --deny-self-hosted-runners", true)]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Atestado_da_maquina_de_alguem_so_e_recusado_por_quem_a_recusa(string runner, string options, bool accepted)
    {
        // Dada uma imagem atestada pelo ci.yml da main, nesta máquina
        await using var github = await FakeGitHubServer.StartAsync();
        github.AddProgram("gh", "gh");
        github.Attest(FakeGitHubServer.DigestOf("abc"), "1111111111111111111111111111111111111111", runner: runner);

        var result = await ProcessRunner.RunAsync(
            Path.Combine(github.Folder, "programas", "gh"),
            ["attestation", "verify", $"oci://{github.Image}@{FakeGitHubServer.DigestOf("abc")}", "--repo", FakeGitHubServer.Repository, .. options.Split(' ')],
            TestContext.Current.CancellationToken,
            environment: new Dictionary<string, string>(StringComparer.Ordinal) { ["GH_TOKEN"] = github.TokenOf(FakeGitHubServer.Account) });

        result.ExitCode.Should().Be(accepted ? 0 : 1, result.Output);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:IT-01")]
    public async Task Terminal_responde_a_pergunta_da_ultima_linha_e_guarda_o_que_estava_na_tela()
    {
        const string Script =
            """
            [[ -t 0 && -t 1 ]] && echo terminal
            read -rp 'Nome? ' nome; read -rsp 'Senha? ' senha; echo; echo "$nome, ${#senha} letras"; printf 'fim\e[2K\n'; exit 3
            """;
        var session = await TerminalSession.RunAsync(
            ["/bin/bash", "-c", Script], "/", new Dictionary<string, string>(StringComparer.Ordinal) { ["PATH"] = "/usr/bin:/bin" },
            [new("Senha", "s3creta\n"), new("Nome", "João\n")]);

        session.ExitCode.Should().Be(3);
        session.Replies.Select(reply => reply.Reply.When).Should().Equal("Nome", "Senha");
        session.Replies[1].Screen.Should().Be("terminal\nNome? João\nSenha? ");
        session.Screen.Should().EndWith("João, 7 letras\nfim\e[2K\n").And.NotContain("s3creta");
    }

    private static async Task<int> CloneAndPushAsync(FakeGitHubServer github, string? token)
    {
        var folder = Path.Combine(github.Folder, "temporarios", Guid.NewGuid().ToString("N"));
        var remote = $"{github.Address}/{FakeGitHubServer.Repository}.git";
        var login = token is null ? "" : $"-c http.extraHeader='Authorization: Basic {Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"x:{token}"))}'";
        var clone = await ProcessRunner.RunAsync("/usr/bin/git", ["clone", "--quiet", remote, folder], TestContext.Current.CancellationToken);
        clone.ExitCode.Should().Be(0, clone.Output);
        var push = await ProcessRunner.RunAsync(
            "/bin/bash",
            ["-c", $"cd '{folder}' && git tag teste && GIT_TERMINAL_PROMPT=0 git -c credential.helper= {login} push --quiet origin refs/tags/teste"],
            TestContext.Current.CancellationToken);
        return push.ExitCode;
    }

    private static async Task<string> CurlAsync(string address, string? header = null) =>
        (await ProcessRunner.RunAsync(
            "/usr/bin/curl", ["-q", "-s", "-i", .. header is null ? Array.Empty<string>() : ["-H", header], address], TestContext.Current.CancellationToken))
        .StandardOutput;
}
