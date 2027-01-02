using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;
using YamlDotNet.RepresentationModel;

namespace Juker.CiTests.Workflows;

/// <summary>
/// SPEC-0060:UT-01 — o <c>publicar.yml</c> só roda quando alguém pede, da <c>main</c>, uma vez por vez, e não dá a ninguém os segredos do
/// ambiente (AB-05). As Actions fixadas e o <c>actionlint</c> são do <see cref="WorkflowLintTests"/>, que lê todos os workflows.
/// </summary>
[Trait("Category", "Unit")]
public sealed class PublishWorkflowContractTests
{
    private static readonly string[] Secrets = ["PUBLICAR_CHAVE", "PUBLICAR_SERVIDOR", "PUBLICAR_KNOWN_HOSTS"];

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void Publicar_so_dispara_a_mao_com_as_tres_acoes_e_a_versao()
    {
        // Dado o publicar.yml
        var workflow = LoadPublish();

        // Então só o workflow_dispatch o dispara: nem PR, nem push, nem outro workflow
        workflow.Triggers.Keys.Should().Equal("workflow_dispatch");
        var inputs = workflow.Triggers["workflow_dispatch"].Child("inputs");
        inputs.Entries().Select(input => input.Key).Should().BeEquivalentTo("acao", "versao");
        inputs.Child("acao").Text("type").Should().Be("choice");
        inputs.Child("acao").Child("options").Texts().Should().BeEquivalentTo("publicar", "voltar", "situacao");
        inputs.Child("versao").Text("required").Should().NotBe("true", "voltar e situacao não têm versão");

        // E o título da execução leva os dois, para o publicar achar a dele
        var title = new WorkflowExpression(new Dictionary<string, string>(StringComparer.Ordinal) { ["inputs.acao"] = "publicar", ["inputs.versao"] = "v1.2.3" })
            .Interpolate(workflow.Root.Text("run-name") ?? "");
        title.Should().Contain("publicar").And.Contain("v1.2.3");
    }

    [Theory]
    [InlineData("refs/heads/main", "main", true)]
    [InlineData("refs/heads/outro", "outro", false)]
    [InlineData("refs/tags/main", "main", false)]
    [InlineData("refs/tags/v1.0.0", "v1.0.0", false)]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void Publicar_so_roda_da_main_e_no_ambiente_producao(string reference, string name, bool runs)
    {
        // Dados os jobs do publicar.yml, pedidos a partir deste ramo ou etiqueta
        var jobs = LoadPublish().Jobs;
        jobs.Should().NotBeEmpty();
        var expression = new WorkflowExpression(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["github.ref"] = reference,
            ["github.ref_name"] = name,
            ["github.ref_type"] = reference.StartsWith("refs/tags/", StringComparison.Ordinal) ? "tag" : "branch",
            ["github.event_name"] = "workflow_dispatch",
        });

        foreach (var job in jobs.Values)
        {
            expression.Condition(job.Text("if")).Should().Be(runs);
            (job.Text("environment") ?? job.Child("environment").Text("name")).Should().Be("producao");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void Uma_publicacao_por_vez_sem_cancelar_a_que_comecou()
    {
        var workflow = LoadPublish();
        var concurrency = workflow.Root.Child("concurrency") ?? workflow.Jobs.Values.Single().Child("concurrency");

        // O grupo é o mesmo para qualquer pedido: com um dado do pedido no nome, dois rodariam juntos
        (concurrency.Text("group") ?? concurrency.Text()).Should().NotBeNullOrWhiteSpace().And.NotContain("inputs").And.NotContain("run_id").And.NotContain("actor");
        (concurrency.Text("cancel-in-progress") ?? "false").Should().Be("false");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void Publicar_so_le_o_repositorio_e_nao_traz_codigo_para_rodar()
    {
        var workflow = LoadPublish();

        // Nenhum escopo além de contents: read, nem no workflow nem nos jobs
        foreach (var permissions in workflow.Jobs.Values.Select(job => job.Child("permissions") ?? workflow.Root.Child("permissions")))
        {
            permissions.Should().BeOfType<YamlMappingNode>();
            permissions.Entries().Select(scope => $"{scope.Key}: {scope.Value.Text()}").Should().BeSubsetOf(["contents: read"]);
        }

        // E nenhum código do repositório roda ao lado dos segredos
        workflow.AllUses().Should().NotContain(uses => uses.StartsWith("./", StringComparison.Ordinal) || Workflow.UsesAction(uses, "actions/checkout"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    [Trait("Spec", "SPEC-0060:UT-07")]
    public void Nenhum_script_recebe_expressao_colada()
    {
        // Dado o publicar.yml, então todo valor chega ao script por variável: colado, a versão viraria comando
        LoadPublish().Jobs.Values.SelectMany(Workflow.Steps).Select(step => step.Text("run")).OfType<string>()
            .Should().NotBeEmpty().And.NotContain(script => script.Contains("${{", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void Os_segredos_so_aparecem_no_passo_do_SSH_e_so_neste_workflow()
    {
        // Dado o publicar.yml
        var workflow = LoadPublish();
        var steps = workflow.Jobs.Values.SelectMany(Workflow.Steps).ToList();

        // Então um passo só recebe segredo, e são os três do ambiente
        var withSecrets = steps.Where(step => step.AllScalars().Any(IsSecret)).ToList();
        withSecrets.Should().ContainSingle();
        withSecrets[0].Text("run").Should().MatchRegex(@"\bssh\b");
        withSecrets[0].Child("env").Entries().Select(entry => entry.Value.Text()).OfType<string>().Where(IsSecret)
            .Should().BeEquivalentTo(Secrets.Select(name => $"${{{{ secrets.{name} }}}}"));

        // E fora dos passos não há nenhum
        workflow.Root.AllScalars().Count(IsSecret).Should().Be(withSecrets[0].AllScalars().Count(IsSecret));

        // E nenhum outro workflow usa o ambiente nem os segredos dele: é o que um PR poderia rodar
        foreach (var name in Workflow.AllFileNames().Where(name => name is not Workflow.PublishFile))
        {
            Workflow.Load(name).Root.AllScalars().Should().NotContain(
                text => text == "producao" || text.Contains("PUBLICAR_", StringComparison.Ordinal), "{0} roda sem ninguém assinar nada", name);
        }
    }

    private static bool IsSecret(string text) => text.Contains("secrets", StringComparison.Ordinal);

    private static Workflow LoadPublish()
    {
        File.Exists(RepositoryPaths.Combine(".github", "workflows", Workflow.PublishFile)).Should().BeTrue("o publicar.yml existe (SPEC-0060, seção 6)");
        return Workflow.Load(Workflow.PublishFile);
    }
}
