using System.Globalization;
using System.Text.RegularExpressions;
using Juker.CiTests.Tooling;
using Xunit;
using YamlDotNet.RepresentationModel;

namespace Juker.CiTests.Workflows;

/// <summary>
/// Roda os passos <c>run:</c> de um job como a máquina do GitHub: cada um num shell com as opções de lá, com <c>env:</c>, <c>if:</c>, saídas
/// de passo e <c>GITHUB_ENV</c>. Um passo <c>uses:</c> não roda. Os programas falsos entram antes no <c>PATH</c>.
/// </summary>
internal sealed partial class JobRunner(Workflow workflow, string folder)
{
    private readonly Dictionary<string, string> _contexts = new(StringComparer.Ordinal)
    {
        ["runner.temp"] = Path.Combine(folder, "temp"),
        ["runner.os"] = "Linux",
        ["github.repository"] = "dona/juker",
        ["github.repository_owner"] = "dona",
        ["github.actor"] = "dona",
        ["github.sha"] = new string('a', 40),
        ["github.token"] = "passe-do-actions",
        ["github.event_name"] = "workflow_dispatch",
        ["github.ref"] = "refs/heads/main",
        ["github.ref_name"] = "main",
        ["github.ref_type"] = "branch",
        ["github.workspace"] = Path.Combine(folder, "trabalho"),
    };

    private readonly Dictionary<string, string> _environment = new(StringComparer.Ordinal);

    /// <summary>A pasta dos programas falsos.</summary>
    public string Programs { get; } = Directory.CreateDirectory(Path.Combine(folder, "programas")).FullName;

    /// <summary>A pasta que some quando o job acaba: <c>RUNNER_TEMP</c>.</summary>
    public string Temporary { get; } = Directory.CreateDirectory(Path.Combine(folder, "temp")).FullName;

    public string Home { get; } = Directory.CreateDirectory(Path.Combine(folder, "casa")).FullName;

    private string Work { get; } = Directory.CreateDirectory(Path.Combine(folder, "trabalho")).FullName;

    public JobRunner With(string context, string value)
    {
        _contexts[context] = value;
        return this;
    }

    /// <summary>O resumo da execução, que é público como o registro.</summary>
    public string Summary() => File.Exists(Path.Combine(folder, "resumo")) ? File.ReadAllText(Path.Combine(folder, "resumo")) : "";

    /// <summary>Roda o job. Sem passar no <c>if:</c> dele, nenhum passo roda.</summary>
    /// <param name="jobId">O job.</param>
    /// <param name="only">Só os passos que passam neste filtro; sem ele, todos os de <c>run:</c>.</param>
    public async Task<IReadOnlyList<StepRun>> RunAsync(string jobId, Func<YamlMappingNode, bool>? only = null)
    {
        var job = workflow.Jobs[jobId];
        if (!new WorkflowExpression(_contexts).Condition(job.Text("if")))
        {
            return [];
        }

        AddEnvironment(workflow.Root);
        AddEnvironment(job);
        List<StepRun> runs = [];
        var failed = false;
        foreach (var step in Workflow.Steps(job).Where(step => step.Text("run") is not null && only?.Invoke(step) != false))
        {
            var run = await RunStepAsync(job, step, failed);
            runs.Add(run);
            if (step.Text("id") is { } id)
            {
                _contexts[$"steps.{id}.outcome"] = !run.Ran ? "skipped" : run.ExitCode == 0 ? "success" : "failure";
                _contexts[$"steps.{id}.conclusion"] = step.Text("continue-on-error") is "true" && run.Ran ? "success" : _contexts[$"steps.{id}.outcome"];
            }

            failed |= run.ExitCode != 0 && step.Text("continue-on-error") is not "true";
        }

        return runs;
    }

    private async Task<StepRun> RunStepAsync(YamlMappingNode job, YamlMappingNode step, bool failed)
    {
        var name = step.Text("name") ?? step.Text("id") ?? step.Text("run")!;
        var environment = new Dictionary<string, string>(_environment, StringComparer.Ordinal);
        foreach (var (key, value) in step.Child("env").Entries())
        {
            environment[key] = new WorkflowExpression(_contexts, failed).Interpolate(value.Text() ?? "");
        }

        // Dentro do passo, o contexto env já tem o que o próprio passo declara
        var contexts = new Dictionary<string, string>(_contexts, StringComparer.Ordinal);
        foreach (var (key, value) in environment)
        {
            contexts[$"env.{key}"] = value;
        }

        var expression = new WorkflowExpression(contexts, failed);
        if (!expression.Condition(step.Text("if")))
        {
            return new StepRun(name, Ran: false, 0, "");
        }

        var script = Path.Combine(folder, $"passo-{Guid.NewGuid():N}.sh");
        await File.WriteAllTextAsync(script, expression.Interpolate(step.Text("run")!), TestContext.Current.CancellationToken);
        foreach (var (key, value) in MachineVariables())
        {
            environment.TryAdd(key, value);
        }

        // Como no registro do GitHub, a saída e os erros ficam juntos
        var result = await ProcessRunner.RunAsync(
            "/bin/bash", ["-c", "exec \"$@\" 2>&1", "passo", .. Shell(job, step), script], TestContext.Current.CancellationToken, Work, environment, input: "");
        File.Delete(script);
        foreach (var (key, value) in ReadPairs("ambiente"))
        {
            _environment[key] = value;
            _contexts[$"env.{key}"] = value;
        }

        foreach (var (key, value) in ReadPairs("saidas"))
        {
            _contexts[$"steps.{step.Text("id")}.outputs.{key}"] = value;
        }

        return new StepRun(name, Ran: true, result.ExitCode, result.StandardOutput);
    }

    private string[] Shell(YamlMappingNode job, YamlMappingNode step) =>
        (step.Text("shell") ?? job.Child("defaults").Child("run").Text("shell") ?? workflow.Root.Child("defaults").Child("run").Text("shell")) switch
        {
            null => ["/bin/bash", "-e"],
            "bash" => ["/bin/bash", "--noprofile", "--norc", "-eo", "pipefail"],
            var other => throw new InvalidOperationException($"O teste não conhece o shell '{other}'."),
        };

    private void AddEnvironment(YamlNode node)
    {
        foreach (var (key, value) in node.Child("env").Entries())
        {
            _environment[key] = new WorkflowExpression(_contexts).Interpolate(value.Text() ?? "");
            _contexts[$"env.{key}"] = _environment[key];
        }
    }

    private Dictionary<string, string> MachineVariables() => new(StringComparer.Ordinal)
    {
        ["PATH"] = $"{Programs}:/usr/bin:/bin",
        ["HOME"] = Home,
        ["LANG"] = "C.UTF-8",
        ["CI"] = "true",
        ["GITHUB_ACTIONS"] = "true",
        ["GITHUB_REPOSITORY"] = _contexts["github.repository"],
        ["GITHUB_SHA"] = _contexts["github.sha"],
        ["GITHUB_REF"] = _contexts["github.ref"],
        ["GITHUB_ACTOR"] = _contexts["github.actor"],
        ["GITHUB_WORKSPACE"] = Work,
        ["GITHUB_ENV"] = Path.Combine(folder, "ambiente"),
        ["GITHUB_OUTPUT"] = Path.Combine(folder, "saidas"),
        ["GITHUB_STEP_SUMMARY"] = Path.Combine(folder, "resumo"),
        ["RUNNER_TEMP"] = Temporary,
    };

    // Um arquivo de nome=valor, ou de nome<<FIM com várias linhas; ele é lido uma vez por passo.
    private List<(string Key, string Value)> ReadPairs(string name)
    {
        var path = Path.Combine(folder, name);
        if (!File.Exists(path))
        {
            return [];
        }

        var text = File.ReadAllText(path);
        File.Delete(path);
        return [.. Pair().Matches(text).Select(match => (match.Groups["key"].Value, string.Create(CultureInfo.InvariantCulture, $"{match.Groups["one"]}{match.Groups["many"]}")))];
    }

    [GeneratedRegex(@"^(?<key>[A-Za-z_][\w-]*)(?:=(?<one>.*)|<<(?<end>.+)\n(?<many>[\s\S]*?)\n?^\k<end>)$", RegexOptions.Multiline | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Pair();
}
