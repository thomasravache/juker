using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>
/// O GitHub de mentira: um repositório de verdade, servido por <c>FakeGitHub/github.py</c> com o registro de imagens, e o
/// <c>estado.json</c> que o <c>gh</c> falso lê. Tudo mora numa pasta que some no fim.
/// </summary>
internal sealed class FakeGitHubServer : IAsyncDisposable
{
    public const string Repository = "dona/juker";

    /// <summary>A conta que publica o app.</summary>
    public const string Account = "dona";

    /// <summary>A conta que está ativa no <c>gh</c> da pessoa. Não escreve no repositório.</summary>
    public const string OtherAccount = "outra";

    public const string CiFile = ".github/workflows/ci.yml";

    private readonly string _clone;
    private readonly Process _server;
    private int _next = 1000;

    private FakeGitHubServer(string folder, Process server, string address)
    {
        Folder = folder;
        _clone = Path.Combine(folder, "autor");
        _server = server;
        Address = address;
    }

    /// <summary>A pasta do mundo.</summary>
    public string Folder { get; }

    /// <summary>O endereço do GitHub e do registro, sem barra no fim.</summary>
    public string Address { get; }

    /// <summary>O nome da imagem do app, sem etiqueta.</summary>
    public string Image => $"{Address["http://".Length..]}/{Repository}";

    public string BareRepository => Path.Combine(Folder, "github", $"{Repository}.git");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Files => RepositoryPaths.Combine("tests", "Juker.CiTests", "Publishing", "FakeGitHub");

    public static async Task<FakeGitHubServer> StartAsync()
    {
        var folder = Directory.CreateTempSubdirectory("juker-publicar-").FullName;
        foreach (var name in new[] { "casa", "temporarios", "programas", "github" })
        {
            Directory.CreateDirectory(Path.Combine(folder, name));
        }

        var state = new JsonObject
        {
            ["repositorio"] = Repository,
            ["contas"] = new JsonObject { [Account] = NewAccount(writes: true), [OtherAccount] = NewAccount(writes: false) },
            ["ativa"] = OtherAccount,
            ["execucoes"] = new JsonArray(),
            ["publicacao"] = new JsonObject { ["passos"] = 2, ["conclusao"] = "success", ["recusa"] = null, ["registro"] = new JsonArray() },
            ["atestados"] = new JsonArray(),
            ["imagens"] = new JsonObject(),
            ["registro_fechado"] = false,
            ["ambientes"] = new JsonObject
            {
                ["producao"] = new JsonObject
                {
                    ["secrets"] = new JsonArray("PUBLICAR_CHAVE", "PUBLICAR_SERVIDOR", "PUBLICAR_KNOWN_HOSTS"),
                    ["variables"] = new JsonObject { ["PUBLICAR_SITE"] = "https://juker.example" },
                },
            },
            ["variables"] = new JsonObject { ["PUBLISH_IMAGE"] = "true" },
        };
        await File.WriteAllTextAsync(Path.Combine(folder, "estado.json"), state.ToJsonString(), Cancellation);

        var start = new ProcessStartInfo("/usr/bin/python3")
        {
            ArgumentList = { "-I", Path.Combine(Files, "github.py"), folder },
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        var server = Process.Start(start)!;
        var port = await server.StandardOutput.ReadLineAsync(Cancellation);
        var github = new FakeGitHubServer(folder, server, $"http://127.0.0.1:{port}");
        await github.CreateRepositoryAsync();
        return github;
    }

    public async ValueTask DisposeAsync()
    {
        _server.StandardInput.Close();
        await _server.WaitForExitAsync(CancellationToken.None);
        _server.Dispose();
        Directory.Delete(Folder, recursive: true);
    }

    // ---- o repositório

    /// <summary>Um commit direto na <c>main</c>. Conteúdo nulo apaga o arquivo.</summary>
    public async Task<string> CommitAsync(string message, params (string Path, string? Content)[] files)
    {
        Write(files);
        return await CommitTreeAsync(message);
    }

    /// <summary>Um PR com o merge que o GitHub faz: o nome do ramo no assunto e o título do PR no corpo.</summary>
    public async Task<string> MergeAsync(int number, string title, params (string Path, string? Content)[] files)
    {
        await GitAsync("switch", "--quiet", "--create", $"ramo-{number}");
        await CommitAsync($"wip: passo do ramo {number}", files);
        await GitAsync("switch", "--quiet", "main");
        await GitAsync("merge", "--quiet", "--no-ff", "--cleanup=verbatim", "-m", MergeMessage(number, title), $"ramo-{number}");
        await GitAsync("branch", "--quiet", "-D", $"ramo-{number}");
        return await HeadAsync();
    }

    public static string MergeMessage(int number, string title) => $"Merge pull request #{number} from {Account}/ramo-{number}\n\n{title}";

    /// <summary>Grava o que foi feito em <c>main</c> no GitHub.</summary>
    public async Task PushAsync(params string[] more) => await GitAsync(["push", "--quiet", "--force", "origin", "main", .. more]);

    /// <summary>Roda o git de verdade na cópia de quem escreve o código, sem nenhuma configuração desta máquina.</summary>
    public async Task<string> GitAsync(params string[] arguments) => await RunGitAsync(_clone, arguments);

    /// <summary>O mesmo, no repositório que está no GitHub.</summary>
    public async Task<string> RemoteGitAsync(params string[] arguments) => await RunGitAsync(BareRepository, arguments);

    /// <summary>Roda comandos na cópia de quem escreve o código, para o que não cabe em <see cref="CommitAsync"/>.</summary>
    public Task<string> RunInCloneAsync(string commands) => RunAsync("/bin/bash", _clone, "-euc", commands);

    public Task<string> HeadAsync() => GitAsync("rev-parse", "HEAD");

    /// <summary>As etiquetas que estão no GitHub, por nome.</summary>
    public async Task<IReadOnlyList<string>> TagsAsync() =>
        (await RemoteGitAsync("for-each-ref", "--format=%(refname:strip=2)", "refs/tags")).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Põe no GitHub uma etiqueta assinada como o <c>publicar</c> assina, sem passar por ele.</summary>
    /// <param name="key">A chave privada, aberta; sem ela, a etiqueta não tem assinatura.</param>
    /// <param name="name">O nome da etiqueta.</param>
    /// <param name="commit">O commit dela.</param>
    public async Task TagAsync(string? key, string name, string commit)
    {
        var message = $"juker {name}\n\nimagem: {Image}@{DigestOf(commit)}\n";
        string[] sign = key is null ? ["--annotate"] : ["--sign"];
        await GitAsync(["-c", "gpg.format=ssh", "-c", $"user.signingkey={key}", "tag", .. sign, "-m", message, name, commit]);
        await GitAsync("push", "--quiet", "origin", $"refs/tags/{name}");
    }

    // ---- a CI, a imagem e o atestado

    /// <summary>A CI verde neste commit, com a imagem publicada e atestada: o que falta para ele poder ser assinado.</summary>
    public void MakeReady(string commit)
    {
        AddRun(commit, CiJobs());
        PublishImage(commit);
        Attest(DigestOf(commit), commit);
    }

    /// <summary>Os jobs do <c>ci.yml</c>, todos verdes.</summary>
    public static IReadOnlyList<FakeJob> CiJobs() =>
        [.. Workflows.CiWorkflowContractTests.RequiredJobs.Select(row => new FakeJob(row.Data))];

    public void AddRun(string commit, IReadOnlyList<FakeJob> jobs, string file = CiFile, string name = "ci", string trigger = "push", string branch = "main")
    {
        var number = ++_next;
        var unfinished = jobs.FirstOrDefault(job => !string.Equals(job.Status, "completed", StringComparison.Ordinal));
        var worst = jobs.Select(job => job.Conclusion).FirstOrDefault(result => result is not ("success" or "skipped" or "neutral")) ?? "success";
        Edit(state => state["execucoes"]!.AsArray().Add(new JsonObject
        {
            ["id"] = number,
            ["nome"] = name,
            ["arquivo"] = file,
            ["titulo"] = "o título do commit",
            ["evento"] = trigger,
            ["ramo"] = branch,
            ["commit"] = commit,
            ["status"] = unfinished is null ? "completed" : "in_progress",
            ["conclusao"] = unfinished is null ? worst : null,
            ["em"] = "2027-01-01T10:00:00Z",
            ["registro"] = new JsonArray(),
            ["jobs"] = new JsonArray([
                .. jobs.Select((job, index) => new JsonObject
                {
                    ["id"] = (number * 100) + index,
                    ["nome"] = job.Name,
                    ["status"] = job.Status,
                    ["conclusao"] = job.Conclusion,
                }),
            ]),
        }));
    }

    /// <summary>Põe no registro a imagem deste commit. Com mais de um conteúdo, cada leitura da etiqueta recebe o próximo.</summary>
    public void PublishImage(string commit, params string[] manifests) => Edit(state =>
        state["imagens"]![commit] = new JsonArray([.. (manifests is [] ? [ManifestOf(commit)] : manifests).Select(text => JsonValue.Create(text))]));

    /// <summary>Um atestado desta imagem. A máquina é a do GitHub (<c>github-hosted</c>) ou a de alguém (<c>self-hosted</c>).</summary>
    public void Attest(
        string digest, string commit, string workflow = CiFile, string reference = "refs/heads/main", string repository = Repository,
        string runner = "github-hosted") =>
        Edit(state => state["atestados"]!.AsArray().Add(new JsonObject
        {
            ["imagem"] = digest,
            ["commit"] = commit,
            ["workflow"] = workflow,
            ["ref"] = reference,
            ["repositorio"] = repository,
            ["maquina"] = runner,
        }));

    public static string ManifestOf(string content) =>
        $$"""{"schemaVersion":2,"mediaType":"application/vnd.docker.distribution.manifest.v2+json","annotations":{"de":"{{content}}"},"layers":[]}""";

    /// <summary>O código da imagem que a CI fez deste commit.</summary>
    public static string DigestOf(string content) =>
        $"sha256:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(ManifestOf(content))))}";

    // ---- o que o gh responde, e o que lhe pediram

    /// <summary>O que o <c>publicar.yml</c> vai escrever no registro quando for chamado, e como vai terminar.</summary>
    /// <param name="lines">As linhas do passo do SSH.</param>
    /// <param name="conclusion">Como a execução termina.</param>
    /// <param name="steps">Quantas vezes alguém precisa olhar até ela terminar; menos que zero, nunca termina.</param>
    public void WorkflowWillSay(IEnumerable<string> lines, string conclusion = "success", int steps = 2) => Edit(state =>
    {
        state["publicacao"]!["conclusao"] = conclusion;
        state["publicacao"]!["passos"] = steps;
        state["publicacao"]!["registro"] = new JsonArray(
            [.. lines.Select(line => new JsonObject { ["passo"] = "Falar com o servidor", ["texto"] = line })]);
    });

    public void Edit(Action<JsonObject> change)
    {
        var path = Path.Combine(Folder, "estado.json");
        var state = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        change(state);
        File.WriteAllText(path, state.ToJsonString());
    }

    public JsonObject State() => JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "estado.json")))!.AsObject();

    /// <summary>A senha desta conta no GitHub, sorteada para este teste.</summary>
    public string TokenOf(string account) => (string)State()["contas"]![account]!["senha"]!;

    /// <summary>Os pedidos à mão que o <c>publicar.yml</c> recebeu.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>> Dispatches() =>
        [.. State()["execucoes"]!.AsArray()
            .Select(run => run!["pedido"])
            .OfType<JsonObject>()
            .Select(fields => fields.ToDictionary(field => field.Key, field => (string)field.Value!, StringComparer.Ordinal))];

    /// <summary>As linhas de um arquivo do mundo, ou nenhuma.</summary>
    public IReadOnlyList<string> Lines(string name)
    {
        var path = Path.Combine(Folder, name);
        return File.Exists(path) ? File.ReadAllLines(path) : [];
    }

    public IReadOnlyList<JsonElement> Records(string name) => [.. Lines(name).Select(line => JsonDocument.Parse(line).RootElement)];

    /// <summary>Instala um programa falso numa pasta deste mundo: sem dizer qual, na dos programas do root.</summary>
    public void AddProgram(string name, string source, string folder = "programas")
    {
        var target = Path.Combine(Folder, folder, name);
        File.Copy(Path.Combine(Files, source), target, overwrite: true);
    }

    private static JsonObject NewAccount(bool writes) => new()
    {
        ["senha"] = $"passe-{RandomNumberGenerator.GetHexString(32, lowercase: true)}",
        ["escreve"] = writes,
    };

    private async Task CreateRepositoryAsync()
    {
        await RunGitAsync(Folder, "init", "--quiet", "--bare", "--initial-branch=main", BareRepository);
        await RunGitAsync(BareRepository, "config", "http.receivepack", "true");
        await RunGitAsync(Folder, "init", "--quiet", "--initial-branch=main", _clone);
        await GitAsync("remote", "add", "origin", BareRepository);
    }

    private void Write((string Path, string? Content)[] files)
    {
        foreach (var (name, content) in files)
        {
            var path = Path.Combine(_clone, name);
            if (content is null)
            {
                File.Delete(path);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }
    }

    private async Task<string> CommitTreeAsync(string message)
    {
        await GitAsync("add", "--all");
        await GitAsync("commit", "--quiet", "--allow-empty", "--cleanup=verbatim", "-m", message);
        return await HeadAsync();
    }

    private static Task<string> RunGitAsync(string folder, params string[] arguments) => RunAsync("/usr/bin/git", folder, arguments);

    private static async Task<string> RunAsync(string program, string folder, params string[] arguments)
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = "/usr/bin:/bin",
            ["LANG"] = "C.UTF-8",
            ["HOME"] = folder,
            ["GIT_CONFIG_GLOBAL"] = "/dev/null",
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_AUTHOR_NAME"] = "Pessoa de Teste",
            ["GIT_AUTHOR_EMAIL"] = "pessoa@example.com",
            ["GIT_COMMITTER_NAME"] = "Pessoa de Teste",
            ["GIT_COMMITTER_EMAIL"] = "pessoa@example.com",
        };
        var result = await ProcessRunner.RunAsync(program, arguments, Cancellation, folder, environment);
        result.ExitCode.Should().Be(0, "o git do teste precisa funcionar: {0}\n{1}", string.Join(' ', arguments), result.Output);
        return result.StandardOutput.Trim();
    }
}
