using AwesomeAssertions;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>SPEC-0060:UT-06 — o que a pessoa lê no fim, e a saída do comando, conforme o que o <c>publicar.yml</c> escreveu.</summary>
[Trait("Category", "Unit")]
public sealed class ServerAnswerTests
{
    private const string Unknown = "Não sei o que aconteceu no servidor. Peça a situação.";

    /// <summary>As frases que um pedido de publicar pode receber, e a saída de cada uma.</summary>
    public static readonly TheoryData<string, int> Sentences = new()
    {
        { "Versão v1.0.1 no ar.", 0 },
        { "A versão v1.0.1 já está no ar.", 0 },
        { "A versão v1.0.1 não ficou pronta. Continua no ar a v1.0.0.", 3 },
        { "Nenhuma versão ficou pronta. Entre no servidor.", 4 },
        { "Versão v1.0.1 no ar, mas o site não respondeu de fora.", 4 },
        { Unknown, 4 },
        { "Pedido recusado.", 1 },
        { "Falta preparar o servidor. Nada mudou.", 1 },
        { "Não consegui falar com o GitHub. Nada mudou.", 1 },
        { "Essa versão não existe.", 1 },
        { "Essa versão não tem a assinatura de quem publica.", 1 },
        { "Essa versão não está na main.", 1 },
        { "Essa versão não é mais nova que a última. Publique de novo, com outro número, ou use voltar.", 1 },
        { "Não consegui baixar a imagem dessa versão. Nada mudou.", 1 },
        { "Os arquivos dessa versão têm um erro. Nada mudou.", 1 },
        { "A cópia do banco falhou. Nada mudou.", 1 },
        { "Menos de 5 GB livres. Nada mudou.", 1 },
        { "Já há uma publicação ou uma cópia em andamento.", 1 },
    };

    /// <summary>Registros mais complicados que uma frase sozinha, com a frase e a saída certas.</summary>
    private static readonly Dictionary<string, (string[] Lines, string Conclusion, string Sentence, int Code)> Logs = new(StringComparer.Ordinal)
    {
        ["no ar, e a conferência de fora falhou depois"] =
            (["resposta: Versão v1.0.1 no ar.", "resposta: Versão v1.0.1 no ar, mas o site não respondeu de fora."], "failure",
                "Versão v1.0.1 no ar, mas o site não respondeu de fora.", 4),
        ["uma frase da tabela e depois um texto estranho"] =
            (["resposta: A versão v1.0.1 não ficou pronta. Continua no ar a v1.0.0.", "resposta: tudo certo", "saída: 0"], "success",
                "A versão v1.0.1 não ficou pronta. Continua no ar a v1.0.0.", 3),
        ["só um texto estranho"] = (["resposta: tudo certo em 203.0.113.7"], "success", Unknown, 4),
        ["uma frase da tabela com algo a mais"] = (["resposta: Versão v1.0.1 no ar. Confie."], "success", Unknown, 4),
        ["a frase sem a palavra resposta"] = (["Versão v1.0.1 no ar."], "success", Unknown, 4),
        ["nenhuma linha, com a execução verde"] = ([], "success", Unknown, 4),
        ["nenhuma linha, com a execução vermelha"] = ([], "failure", Unknown, 4),
        ["recusa, com a execução verde"] = (["resposta: Essa versão não existe."], "success", "Essa versão não existe.", 1),
    };

    public static TheoryData<string> LogCases => [.. Logs.Keys];

    [Theory]
    [MemberData(nameof(Sentences))]
    [Trait("Spec", "SPEC-0060:UT-06")]
    public Task Mostra_a_frase_do_servidor_e_sai_com_o_codigo_dela(string sentence, int code) =>
        ShouldEndWithAsync(WorkflowLog.Answer(sentence), code == 0 ? "success" : "failure", sentence, code);

    [Theory]
    [MemberData(nameof(LogCases))]
    [Trait("Spec", "SPEC-0060:UT-06")]
    public Task Vale_a_ultima_frase_da_tabela_e_nada_mais_do_registro(string name)
    {
        var (lines, conclusion, sentence, code) = Logs[name];
        return ShouldEndWithAsync(WorkflowLog.Of(lines), conclusion, sentence, code);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-06")]
    public async Task Execucao_que_nunca_termina_acaba_em_nao_sei()
    {
        await using var computer = await PublishingComputer.StartAsync();
        await computer.InstallAsync(seconds: 2);
        await computer.ReleaseAsync("fix: conta certa");
        computer.GitHub.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."), steps: -1);

        var session = await computer.PublishAsync();

        session.LastLines().Should().Contain(Unknown);
        session.ExitCode.Should().Be(4);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-06")]
    public async Task Le_a_propria_execucao_e_nao_outra_que_terminou_antes_ou_depois()
    {
        // Dadas outras execuções do publicar.yml, que já terminaram com outras frases
        await using var computer = await PublishingComputer.StartAsync();
        var github = computer.GitHub;
        await computer.ReleaseAsync("fix: conta certa");
        foreach (var title in new[] { "publicar v1.0.0", "voltar", "publicar v1.0.10", "situacao" })
        {
            github.AddRun(computer.FirstCommit, [new FakeJob("publicar")], PublishingComputer.Workflow, "publicar", "workflow_dispatch");
            github.Edit(state =>
            {
                var run = state["execucoes"]!.AsArray()[^1]!;
                run["titulo"] = title;
                run["registro"] = new System.Text.Json.Nodes.JsonArray(
                    new System.Text.Json.Nodes.JsonObject { ["passo"] = "x", ["texto"] = "resposta: Nenhuma versão ficou pronta. Entre no servidor." });
            });
        }

        github.WorkflowWillSay(WorkflowLog.Answer("Versão v1.0.1 no ar."));

        var session = await computer.PublishAsync();

        session.LastLines().Should().Contain("Versão v1.0.1 no ar.");
        session.ExitCode.Should().Be(0);
    }

    private static async Task ShouldEndWithAsync(IReadOnlyList<string> log, string conclusion, string sentence, int code)
    {
        // Dada uma versão pronta, e o que o publicar.yml vai escrever
        await using var computer = await PublishingComputer.StartAsync();
        await computer.ReleaseAsync("fix: conta certa");
        computer.GitHub.WorkflowWillSay(log, conclusion);

        // Quando a pessoa publica
        var session = await computer.PublishAsync();

        // Então ela lê a frase, sozinha na linha, e a saída é a da frase
        session.Screen.Split('\n').Should().Contain(sentence, "tela:\n{0}", session.Screen);
        session.ExitCode.Should().Be(code, "tela:\n{0}", session.Screen);
        computer.GitHub.Dispatches().Should().ContainSingle("o pedido é feito uma vez só");
    }
}
