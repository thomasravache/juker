using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>
/// SPEC-0060:UT-04 — quando algo não está certo, nenhuma etiqueta sai deste computador, o <c>publicar.yml</c> não é chamado e a pessoa lê o
/// motivo (AB-04).
/// </summary>
[Trait("Category", "Unit")]
public sealed class RefusalToSignTests
{
    private const string OtherFile = ".github/workflows/outro.yml";

    /// <summary>A CI deste commit, de um jeito que não é verde.</summary>
    private static readonly Dictionary<string, Action<FakeGitHubServer, string, string>> NotGreen = new(StringComparer.Ordinal)
    {
        ["um job vermelho"] = (github, commit, _) => github.AddRun(commit, With("e2e", new("e2e", Conclusion: "failure"))),
        ["um job cancelado"] = (github, commit, _) => github.AddRun(commit, With("unit", new("unit", Conclusion: "cancelled"))),
        ["um job que estourou o tempo"] = (github, commit, _) => github.AddRun(commit, With("unit", new("unit", Conclusion: "timed_out"))),
        ["um job pulado, com a execução verde"] = (github, commit, _) => github.AddRun(commit, With("security", new("security", Conclusion: "skipped"))),
        ["um job neutro, com a execução verde"] = (github, commit, _) => github.AddRun(commit, With("sdd", new("sdd", Conclusion: "neutral"))),
        ["um job que falta, com a execução verde"] = (github, commit, _) => github.AddRun(commit, [.. FakeGitHubServer.CiJobs().Where(job => job.Name is not "e2e")]),
        ["ainda rodando"] = (github, commit, _) => github.AddRun(commit, With("image", new("image", "in_progress", null))),
        ["ainda na fila"] = (github, commit, _) => github.AddRun(commit, [.. FakeGitHubServer.CiJobs().Select(job => new FakeJob(job.Name, "queued", null))]),
        ["nenhuma execução"] = (_, _, _) => { },
        ["verde só no commit de antes"] = (github, _, before) => github.AddRun(before, FakeGitHubServer.CiJobs()),
        ["verde só noutro workflow com o mesmo nome"] = (github, commit, _) => github.AddRun(commit, FakeGitHubServer.CiJobs(), OtherFile),
        ["vermelha no ci.yml e verde noutro workflow"] = (github, commit, _) =>
        {
            github.AddRun(commit, With("e2e", new("e2e", Conclusion: "failure")));
            github.AddRun(commit, FakeGitHubServer.CiJobs(), OtherFile);
        },
        ["verde no PR e vermelha na main"] = (github, commit, _) =>
        {
            github.AddRun(commit, With("integration", new("integration", Conclusion: "failure")));
            github.AddRun(commit, FakeGitHubServer.CiJobs(), trigger: "pull_request", branch: "ramo-7");
        },
        ["verde só noutro ramo"] = (github, commit, _) => github.AddRun(commit, FakeGitHubServer.CiJobs(), branch: "outro"),
    };

    /// <summary>Atestados que existem, mas não são do <c>ci.yml</c>, da <c>main</c> e deste commit.</summary>
    private static readonly Dictionary<string, Action<FakeGitHubServer, string, string>> WrongAttestation = new(StringComparer.Ordinal)
    {
        ["nenhum"] = (_, _, _) => { },
        ["de outro workflow, noutro ramo"] = (github, image, commit) => github.Attest(image, commit, OtherFile, "refs/heads/outro"),
        ["de outro workflow, na main"] = (github, image, commit) => github.Attest(image, commit, OtherFile),
        ["do ci.yml de outro ramo"] = (github, image, commit) => github.Attest(image, commit, reference: "refs/heads/outro"),
        ["do ci.yml de uma etiqueta chamada main"] = (github, image, commit) => github.Attest(image, commit, reference: "refs/tags/main"),
        ["do ci.yml da main, mas de outro commit"] = (github, image, _) => github.Attest(image, new string('1', 40)),
        ["do ci.yml da main, mas feito na máquina de alguém"] = (github, image, commit) => github.Attest(image, commit, runner: "self-hosted"),
        ["de outro repositório"] = (github, image, commit) => github.Attest(image, commit, repository: "estranho/juker"),
    };

    /// <summary>O que a pessoa ainda não fez no GitHub, e a palavra que a frase tem de ter.</summary>
    private static readonly Dictionary<string, (Action<FakeGitHubServer> Change, string Says)> Unprepared = new(StringComparer.Ordinal)
    {
        ["sem o ambiente"] = (github => github.Edit(state => state["ambientes"]!.AsObject().Clear()), "producao"),
        ["sem a chave do GitHub"] = (github => github.Edit(state => Production(state)["secrets"]!.AsArray().RemoveAt(0)), "PUBLICAR_CHAVE"),
        ["sem o servidor"] = (github => github.Edit(state => Production(state)["secrets"]!.AsArray().RemoveAt(1)), "PUBLICAR_SERVIDOR"),
        ["sem a identidade do servidor"] = (github => github.Edit(state => Production(state)["secrets"]!.AsArray().RemoveAt(2)), "PUBLICAR_KNOWN_HOSTS"),
        ["sem o site"] = (github => github.Edit(state => Production(state)["variables"]!.AsObject().Clear()), "PUBLICAR_SITE"),
        ["sem publicar a imagem"] = (github => github.Edit(state =>
        {
            state["variables"]!.AsObject().Clear();
            state["imagens"]!.AsObject().Clear();
        }), "PUBLISH_IMAGE"),
    };

    public static TheoryData<string> NotGreenCases => [.. NotGreen.Keys];

    public static TheoryData<string> AttestationCases => [.. WrongAttestation.Keys];

    public static TheoryData<string> UnpreparedCases => [.. Unprepared.Keys];

    [Theory]
    [MemberData(nameof(NotGreenCases))]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Sem_a_CI_verde_neste_commit_nao_pede_a_senha(string name)
    {
        // Dados a imagem e o atestado certos, e a CI que não está verde
        await using var computer = await PublishingComputer.StartAsync();
        var commit = await computer.GitHub.CommitAsync("fix: conta certa", ("src/a.cs", "a"));
        await computer.GitHub.PushAsync();
        computer.GitHub.PublishImage(commit);
        computer.GitHub.Attest(FakeGitHubServer.DigestOf(commit), commit);
        NotGreen[name](computer.GitHub, commit, computer.FirstCommit);

        await ShouldRefuseAsync(computer, @"\bCI\b");
    }

    [Theory]
    [MemberData(nameof(AttestationCases))]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Imagem_trocada_no_registro_nao_passa_pelo_atestado_de_outro_lugar(string name)
    {
        // Dada a CI verde, e no registro outra imagem, com um atestado que não serve
        await using var computer = await PublishingComputer.StartAsync();
        var commit = await computer.ReleaseAsync("fix: conta certa");
        computer.GitHub.PublishImage(commit, FakeGitHubServer.ManifestOf("trocada"));
        WrongAttestation[name](computer.GitHub, FakeGitHubServer.DigestOf("trocada"), commit);

        await ShouldRefuseAsync(computer, "(?i)atestado");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Atestado_e_pedido_com_o_repositorio_o_ci_yml_a_main_e_o_commit_que_vai_ser_assinado()
    {
        await using var computer = await PublishingComputer.StartAsync();
        var commit = await computer.ReleaseAsync("fix: conta certa");
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));

        var session = await computer.PublishAsync();

        session.ExitCode.Should().Be(0, "tela:\n{0}", session.Screen);
        var asked = computer.GitHub.Records("chamadas.jsonl")
            .Select(call => string.Join(' ', call.GetProperty("argumentos").EnumerateArray().Select(argument => argument.GetString())))
            .Where(call => call.StartsWith("attestation verify", StringComparison.Ordinal));
        asked.Should().ContainSingle().Which.Should().ContainAll(
            $"oci://{computer.GitHub.Image}@{FakeGitHubServer.DigestOf(commit)}", FakeGitHubServer.Repository, FakeGitHubServer.CiFile, "refs/heads/main", commit);
        (await computer.ReadTagAsync("v1.0.1")).Commit.Should().Be(commit);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Imagem_trocada_entre_a_conferencia_e_a_assinatura_nao_e_assinada()
    {
        // Dada uma etiqueta do registro que só na primeira leitura é a da CI
        await using var computer = await PublishingComputer.StartAsync();
        var commit = await computer.ReleaseAsync("fix: conta certa");
        computer.GitHub.PublishImage(commit, FakeGitHubServer.ManifestOf(commit), FakeGitHubServer.ManifestOf("trocada"));
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));

        await computer.PublishAsync();

        // Então a trocada não vai na etiqueta, nem que para isso nada seja publicado
        if ((await computer.GitHub.TagsAsync()).Contains("v1.0.1", StringComparer.Ordinal))
        {
            (await computer.ReadTagAsync("v1.0.1")).Message.Should().EndWith(FakeGitHubServer.DigestOf(commit));
        }
        else
        {
            computer.GitHub.Dispatches().Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Imagem_que_so_baixa_com_conta_nao_serve()
    {
        // Dado um pacote fechado, que abre com a conta do app
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");
        computer.GitHub.Edit(state => state["registro_fechado"] = true);

        await ShouldRefuseAsync(computer, "(?i)p[úu]blic[oa]");
    }

    [Theory]
    [MemberData(nameof(UnpreparedCases))]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task O_que_falta_preparar_no_GitHub_e_dito_pelo_nome(string name)
    {
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");
        Unprepared[name].Change(computer.GitHub);

        await ShouldRefuseAsync(computer, Unprepared[name].Says);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Senha_errada_nao_publica()
    {
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");

        var session = await computer.PublishAsync(Questions.PasswordIs("senha errada", times: 9));

        session.ExitCode.Should().Be(1, "tela:\n{0}", session.Screen);
        session.LastLines().Should().MatchRegex("(?i)senha");
        await computer.ShouldHaveSentNothingAsync();
    }

    [Theory]
    [InlineData("sem terminal nenhum")]
    [InlineData("com as respostas vindo de outro programa")]
    [InlineData("com a tela indo para um arquivo")]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task So_assina_num_terminal_de_verdade(string kind)
    {
        // Dado tudo certo, e a senha certa à mão
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");
        var answers = $"{FakeGitHubServer.Account}\n{FakeGitHubServer.Repository}\n\n{computer.Password}\n";

        // Quando o publicar roda sem ninguém lendo a tela
        int code;
        string screen;
        if (kind is "sem terminal nenhum")
        {
            var result = await ProcessRunner.RunAsync(
                "/usr/bin/setsid", ["--wait", computer.Program, "juker"], TestContext.Current.CancellationToken, computer.Home, computer.Environment, answers);
            (code, screen) = (result.ExitCode, result.Output);
        }
        else
        {
            var output = Path.Combine(computer.GitHub.Folder, "tela");
            string[] command = kind is "com a tela indo para um arquivo"
                ? ["/bin/bash", "-c", "\"$0\" juker > \"$1\"", computer.Program, output]
                : ["/bin/bash", "-c", "set -o pipefail; printf '%s' \"$1\" | \"$0\" juker", computer.Program, answers];
            var session = await TerminalSession.RunAsync(command, computer.Home, computer.Environment, Questions.Usual(computer.Password));
            (code, screen) = (session.ExitCode, session.Screen + (File.Exists(output) ? await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken) : ""));
        }

        // Então ele recusa
        code.Should().Be(1, "tela:\n{0}", screen);
        screen.Should().MatchRegex("(?i)terminal");
        await computer.ShouldHaveSentNothingAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Sem_a_chave_diz_como_cria_la()
    {
        await using var computer = await PublishingComputer.StartWithoutKeyAsync();
        await computer.ReleaseAsync("fix: conta certa");

        var session = await computer.PublishAsync();

        session.ExitCode.Should().Be(1);
        session.Screen.Should().Contain("publicar criar-chave");
        (await computer.GitHub.TagsAsync()).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task GitHub_fora_do_ar_para_antes_de_tudo()
    {
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");

        // A porta 1 desta máquina não atende ninguém
        await computer.InstallAsync(address: "http://127.0.0.1:1");

        await ShouldRefuseAsync(computer, "GitHub");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task Numero_que_outro_tomou_enquanto_a_pessoa_digitava_nao_e_trocado_nem_publicado()
    {
        // Dada uma etiqueta que chega ao GitHub com o mesmo número, antes da senha
        await using var computer = await PublishingComputer.StartAsync();
        var commit = await computer.ReleaseAsync("fix: conta certa");
        string[] take = ["/usr/bin/git", "--git-dir", computer.GitHub.BareRepository, "update-ref", "refs/tags/v1.0.1", commit];

        var session = await computer.PublishAsync(Questions.PasswordIs(computer.Password) with { Before = take });

        // Então a que chegou antes fica como está, e nada é pedido ao servidor
        session.ExitCode.Should().Be(1, "tela:\n{0}", session.Screen);
        (await computer.GitHub.RemoteGitAsync("rev-parse", "refs/tags/v1.0.1")).Should().Be(commit);
        computer.GitHub.Dispatches().Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-04")]
    public async Task GitHub_que_recusa_o_pedido_sai_com_1()
    {
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");
        computer.GitHub.Edit(state => state["publicacao"]!["recusa"] = "Workflow does not have 'workflow_dispatch' trigger");

        var session = await computer.PublishAsync();

        session.ExitCode.Should().Be(1, "nada foi pedido ao servidor. Tela:\n{0}", session.Screen);
    }

    private static IReadOnlyList<FakeJob> With(string name, FakeJob other) =>
        [.. FakeGitHubServer.CiJobs().Select(job => string.Equals(job.Name, name, StringComparison.Ordinal) ? other : job)];

    private static System.Text.Json.Nodes.JsonNode Production(System.Text.Json.Nodes.JsonObject state) => state["ambientes"]!["producao"]!;

    // A conferência vem antes da senha: o que não pode entrar não chega a pedi-la.
    private static async Task ShouldRefuseAsync(PublishingComputer computer, string reason)
    {
        var session = await computer.PublishAsync();

        session.ExitCode.Should().Be(1, "tela:\n{0}", session.Screen);
        session.Asked(Questions.Password).Should().BeFalse("ele confere antes de pedir a senha. Tela:\n{0}", session.Screen);
        session.LastLines().Should().MatchRegex(reason);
        await computer.ShouldHaveSentNothingAsync();
    }
}
