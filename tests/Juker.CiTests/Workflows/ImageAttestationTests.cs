using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Workflows;

/// <summary>
/// SPEC-0060:UT-01 — o job <c>image</c> do <c>ci.yml</c> atesta a origem da imagem só quando a publica, só ele tem as permissões disso, e sem
/// publicar ele continua fazendo o que fazia.
/// </summary>
[Trait("Category", "Unit")]
[UnsupportedOSPlatform("windows")]
public sealed class ImageAttestationTests : IDisposable
{
    private const string Digest = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string Image = "ghcr.io/dona/juker";

    private static readonly string[] AttestActions = ["actions/attest", "actions/attest-build-provenance"];

    private readonly string _folder = Directory.CreateTempSubdirectory("juker-image-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("true", "push", "refs/heads/main", true)]
    [InlineData("", "push", "refs/heads/main", false)]
    [InlineData("false", "push", "refs/heads/main", false)]
    [InlineData("true", "pull_request", "refs/pull/7/merge", false)]
    [InlineData("true", "push", "refs/heads/outro", false)]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void Atestado_so_sai_quando_a_imagem_e_publicada(string variable, string trigger, string reference, bool attests)
    {
        // Dado o job image, com a variável e o gatilho deste caso
        var image = LoadImage();
        var contexts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vars.PUBLISH_IMAGE"] = variable,
            ["github.event_name"] = trigger,
            ["github.ref"] = reference,
            ["github.repository_owner"] = "dona",
            ["github.repository"] = "dona/juker",
            ["steps.container.outputs.digest"] = Digest,
            ["steps.container.outcome"] = "success",
        };
        contexts["env.PUBLISH"] = new WorkflowExpression(contexts).Interpolate(image.Child("env").Text("PUBLISH")!);

        // Então um passo só atesta, e só quando publica
        var steps = Workflow.Steps(image).ToList();
        var attest = steps.Should().ContainSingle(step => AttestActions.Any(action => Workflow.UsesAction(step.Text("uses") ?? "", action))).Which;
        new WorkflowExpression(contexts).Condition(attest.Text("if")).Should().Be(attests);

        // E atesta a imagem que saiu do passo anterior, pelo código dela
        var inputs = attest.Child("with");
        new WorkflowExpression(contexts).Interpolate(inputs.Text("subject-digest") ?? "").Should().Be(Digest);
        new WorkflowExpression(contexts).Interpolate(inputs.Text("subject-name") ?? "").Should().Be(Image, "sem a etiqueta, que pode mudar");
        steps.IndexOf(attest).Should().BeGreaterThan(steps.FindIndex(step => step.Text("id") is "container"));

        // E, sem publicar, só ele e o login ficam de fora
        steps.Count(step => !new WorkflowExpression(contexts).Condition(step.Text("if"))).Should().Be(attests ? 0 : 2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void So_o_job_image_escreve_pacote_identidade_e_atestado()
    {
        var workflow = Workflow.Load(Workflow.CiFile);

        LoadImage().Child("permissions").Entries().Select(scope => $"{scope.Key}: {scope.Value.Text()}")
            .Should().BeEquivalentTo("contents: read", "packages: write", "id-token: write", "attestations: write");
        foreach (var (name, job) in workflow.Jobs.Where(job => job.Key is not "image"))
        {
            (job.Child("permissions") ?? workflow.Root.Child("permissions")).Entries()
                .Should().NotContain(scope => scope.Value.Text() == "write", "o job {0} só lê", name);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public void O_job_image_nao_restaura_cache_e_os_outros_continuam_com_o_deles()
    {
        // Dado o ci.yml, em que um job de PR ou de outro ramo também pode gravar cache
        var jobs = Workflow.Load(Workflow.CiFile).Jobs;

        // Então a imagem que se assina nasce só do código e do que vem do registro de pacotes
        CachesOf(LoadImage()).Should().BeEmpty("o que outro job deixou no cache entraria na imagem assinada");

        // E os outros jobs com .NET seguem guardando os pacotes
        jobs.Where(job => job.Key is not ("image" or "sdd")).Where(job => !CachesOf(job.Value).Any()).Select(job => job.Key).Should().BeEmpty();
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("true", true)]
    [Trait("Spec", "SPEC-0060:UT-01")]
    public async Task O_passo_que_monta_a_imagem_continua_igual_com_e_sem_publicar(string variable, bool publishes)
    {
        // Dado o passo da imagem, com um dotnet falso que só escreve o código dela
        LoadImage();
        var runner = new JobRunner(Workflow.Load(Workflow.CiFile), _folder).With("vars.PUBLISH_IMAGE", variable).With("github.event_name", "push");
        var arguments = Path.Combine(_folder, "argumentos");
        var dotnet = Path.Combine(runner.Programs, "dotnet");
        await File.WriteAllTextAsync(
            dotnet,
            $"""
            #!/bin/bash
            printf '%s\n' "$@" > '{arguments}'
            for argument in "$@"; do
              [[ "$argument" != -getResultOutputFile:* ]] || echo '{Digest}' > "$(cut -d: -f2- <<< "$argument")"
            done
            """,
            TestContext.Current.CancellationToken);
        File.SetUnixFileMode(dotnet, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        // Quando ele roda
        var steps = await runner.RunAsync("image", step => step.Text("id") is "container");

        // Então monta a imagem, diz o código e só fala com o registro quando publica
        steps.Should().ContainSingle().Which.ExitCode.Should().Be(0, steps[0].Log);
        var asked = await File.ReadAllLinesAsync(arguments, TestContext.Current.CancellationToken);
        asked.Should().Contain(["publish", "-t:PublishContainer", "-p:ContainerRepository=dona/juker", $"-p:ContainerImageTag={new string('a', 40)}"]);
        asked.Count(argument => argument.Contains("ContainerRegistry", StringComparison.Ordinal)).Should().Be(publishes ? 1 : 0);
        steps[0].Log.Should().Contain(Digest).And.Contain(publishes ? "publicada em" : "sem publicar");
    }

    // Os passos que restauram cache: o actions/cache, inteiro ou só a parte de ler, e o cache embutido de outra action, como o setup-dotnet.
    private static IEnumerable<string> CachesOf(YamlDotNet.RepresentationModel.YamlMappingNode job) =>
        Workflow.Steps(job)
            .Where(step => (step.Text("uses") ?? "").Split('@')[0].Contains("cache", StringComparison.OrdinalIgnoreCase)
                || (step.Child("with").Text("cache") ?? "false") is not "false")
            .Select(step => step.Text("uses") ?? "");

    private static YamlDotNet.RepresentationModel.YamlMappingNode LoadImage()
    {
        File.Exists(RepositoryPaths.Combine(".github", "workflows", Workflow.CiFile)).Should().BeTrue();
        return Workflow.Load(Workflow.CiFile).Jobs["image"];
    }
}
