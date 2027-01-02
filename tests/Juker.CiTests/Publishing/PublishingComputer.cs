using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Publishing;

/// <summary>
/// O computador de quem publica: uma pasta pessoal só do teste, a pasta de programas "do root" e o <c>publicar</c> do repositório
/// instalado nela com outras constantes. O GitHub dele é o <see cref="FakeGitHubServer"/>.
/// </summary>
/// <remarks>
/// Na pasta de programas, o <c>git</c>, o <c>curl</c> e o <c>ssh-keygen</c> são os de verdade, atrás de um que anota a chamada; o
/// <c>gh</c> e o <c>sudo</c> são falsos; e o resto é desta máquina. Assim, nem um <c>gh</c> de verdade é chamado por engano.
/// </remarks>
internal sealed class PublishingComputer : IAsyncDisposable
{
    public const string Workflow = ".github/workflows/publicar.yml";
    public const string ProgramInRepository = "deploy/servidor/publicar.sh";

    /// <summary>A primeira versão que entra na lista, antes de qualquer mudança dos testes.</summary>
    public const string FirstTitle = "feat: o começo de tudo";

    private static readonly string[] Recorded = ["git", "curl", "ssh-keygen"];

    // Fora da pasta de programas: os que têm um falso ou um que anota no lugar, e os que falariam com fora.
    private static readonly string[] Hidden = [.. Recorded, "gh", "sudo", "ssh", "scp", "sftp", "docker", "podman", "wget", "pkexec", "doas"];

    private PublishingComputer(FakeGitHubServer github)
    {
        GitHub = github;
        Password = $"frase {RandomNumberGenerator.GetHexString(12, lowercase: true)}";
    }

    public FakeGitHubServer GitHub { get; }

    /// <summary>A senha da chave de quem assina, sorteada para este teste.</summary>
    public string Password { get; }

    public string Home => Path.Combine(GitHub.Folder, "casa");

    /// <summary>Onde o <c>publicar</c> está instalado.</summary>
    public string Program => Path.Combine(GitHub.Folder, "instalado", "publicar");

    /// <summary>A mesma chave de quem assina, sem senha: com ela, o teste assina sem passar pelo <c>publicar</c>.</summary>
    public string OpenKey => Path.Combine(GitHub.Folder, "chaves", "aberta");

    /// <summary>A segunda via, com a senha.</summary>
    public string SecondCopy => Path.Combine(GitHub.Folder, "chaves", "segunda-via");

    /// <summary>O commit da <c>v1.0.0</c>.</summary>
    public string FirstCommit { get; private set; } = "";

    /// <summary>O ambiente de uma pessoa comum, sem nada de estranho.</summary>
    public Dictionary<string, string> Environment => new(StringComparer.Ordinal)
    {
        ["HOME"] = Home,
        ["PATH"] = "/usr/local/bin:/usr/bin:/bin",
        ["TERM"] = "xterm-256color",
        ["LANG"] = "C.UTF-8",
        ["USER"] = "pessoa",
        ["SHELL"] = "/bin/bash",
    };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>O computador pronto: o programa instalado, a chave no lugar e a <c>v1.0.0</c> assinada no GitHub.</summary>
    public static async Task<PublishingComputer> StartAsync()
    {
        var computer = await StartWithoutKeyAsync();
        await computer.GitHub.TagAsync(computer.OpenKey, "v1.0.0", computer.FirstCommit);
        await computer.InstallKeyAsync();
        return computer;
    }

    /// <summary>Só o programa instalado, com o código no GitHub: nem chave, nem versão.</summary>
    public static async Task<PublishingComputer> StartWithoutKeyAsync()
    {
        var computer = new PublishingComputer(await FakeGitHubServer.StartAsync());
        try
        {
            computer.PreparePrograms();
            await computer.CreateKeysAsync();
            await computer.InstallAsync();
            computer.FirstCommit = await computer.GitHub.CommitAsync(FirstTitle, await computer.FirstFilesAsync());
            await computer.GitHub.PushAsync();
            return computer;
        }
        catch
        {
            await computer.DisposeAsync();
            throw;
        }
    }

    public ValueTask DisposeAsync() => GitHub.DisposeAsync();

    /// <summary>Instala o <c>publicar.sh</c> deste repositório, com os endereços e as pastas do teste.</summary>
    /// <param name="address">Outro endereço para o GitHub.</param>
    /// <param name="seconds">Quanto ele espera pelo servidor.</param>
    public async Task InstallAsync(string? address = null, int seconds = 20)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Program)!);
        var result = await ProcessRunner.RunAsync(
            "bash",
            [
                RepositoryPaths.Combine("tests", "Juker.CiTests", "Publishing", "Computer", "instalar.sh"),
                RepositoryPaths.Combine("deploy", "servidor", "publicar.sh"), Program,
                $"GITHUB={address ?? GitHub.Address}", $"REGISTRO={GitHub.Address}",
                $"PROGRAMAS={Path.Combine(GitHub.Folder, "programas")}:{Path.Combine(GitHub.Folder, "espelho")}",
                $"INSTALADO={Program}", $"TEMPORARIOS={Path.Combine(GitHub.Folder, "temporarios")}", "INTERVALO=0",
                string.Create(System.Globalization.CultureInfo.InvariantCulture, $"ESPERA={seconds}"),
            ],
            Cancellation);
        result.ExitCode.Should().Be(0, "o publicar.sh se instala com outras constantes: {0}", result.Output);
    }

    /// <summary>Põe a segunda via da chave nesta pasta pessoal, como num computador novo.</summary>
    public async Task<TerminalSession> InstallKeyAsync()
    {
        var session = await RunAsync(["criar-chave", SecondCopy], [Questions.PasswordIs(Password)]);
        session.ExitCode.Should().Be(0, "a segunda via entra. Tela:\n{0}", session.Screen);
        return session;
    }

    /// <summary>Um PR entra na <c>main</c>, com a CI verde e a imagem pronta.</summary>
    public async Task<string> ReleaseAsync(string title, params (string Path, string? Content)[] files)
    {
        var commit = await GitHub.MergeAsync(7, title, files);
        await GitHub.PushAsync();
        GitHub.MakeReady(commit);
        return commit;
    }

    /// <summary>Roda <c>publicar juker</c> no terminal, aceitando o que ele sugere e digitando a senha certa.</summary>
    /// <param name="first">Respostas que valem antes das de sempre.</param>
    public Task<TerminalSession> PublishAsync(params Reply[] first) => RunAsync(["juker"], [.. first, .. Questions.Usual(Password)]);

    public async Task<TerminalSession> RunAsync(
        IReadOnlyList<string> arguments, IReadOnlyList<Reply> replies, IReadOnlyDictionary<string, string>? environment = null, string? folder = null)
    {
        var session = await TerminalSession.RunAsync([Program, .. arguments], folder ?? Home, environment ?? Environment, replies);
        ShouldBeKnown();
        return session;
    }

    /// <summary>Confere que nada saiu deste computador: nem etiqueta nova, nem pedido ao <c>publicar.yml</c>.</summary>
    public async Task ShouldHaveSentNothingAsync(params string[] existing)
    {
        (await GitHub.TagsAsync()).Should().BeEquivalentTo(existing is [] ? ["v1.0.0"] : existing, "nenhuma etiqueta é enviada");
        GitHub.Dispatches().Should().BeEmpty("o publicar.yml não é chamado");
    }

    /// <summary>A linha <c>imagem:</c> e o commit de uma etiqueta que está no GitHub.</summary>
    public async Task<(string Message, string Commit)> ReadTagAsync(string name)
    {
        (await GitHub.TagsAsync()).Should().Contain(name);
        return (
            await GitHub.RemoteGitAsync("for-each-ref", "--format=%(contents:subject)%0a%0a%(contents:body)", $"refs/tags/{name}"),
            await GitHub.RemoteGitAsync("rev-parse", $"refs/tags/{name}^{{commit}}"));
    }

    /// <summary>Confere a assinatura de uma etiqueta do GitHub como o servidor vai conferir.</summary>
    public async Task<bool> IsSignedAsync(string name)
    {
        var allowed = Path.Combine(GitHub.Folder, "assinantes");
        var line = (await File.ReadAllTextAsync($"{OpenKey}.pub", Cancellation)).Split(' ');
        await File.WriteAllTextAsync(allowed, $"publicar namespaces=\"git\" {line[0]} {line[1].Trim()}\n", Cancellation);
        var result = await ProcessRunner.RunAsync(
            "/usr/bin/git",
            ["-c", "gpg.format=ssh", "-c", $"gpg.ssh.allowedSignersFile={allowed}", "verify-tag", name],
            Cancellation,
            GitHub.BareRepository,
            new Dictionary<string, string>(StringComparer.Ordinal) { ["PATH"] = "/usr/bin:/bin", ["HOME"] = GitHub.Folder, ["GIT_CONFIG_GLOBAL"] = "/dev/null" });
        return result.ExitCode == 0;
    }

    /// <summary>Cria uma chave de assinar. Sem senha, ela assina sem perguntar.</summary>
    public async Task<string> NewKeyAsync(string name, string password = "")
    {
        var path = Path.Combine(GitHub.Folder, "chaves", name);
        await KeygenAsync("-q", "-t", "ed25519", "-a", "1", "-C", "publicar", "-N", password, "-f", path);
        return path;
    }

    // O gh falso conhecia tudo o que lhe pediram? Se não, o teste não prova nada.
    private void ShouldBeKnown() =>
        GitHub.Lines("desconhecidos.jsonl").Should().BeEmpty("o gh falso precisa aprender isso, em Publishing/FakeGitHub/gh");

    private static async Task KeygenAsync(params string[] arguments)
    {
        var result = await ProcessRunner.RunAsync("/usr/bin/ssh-keygen", arguments, Cancellation);
        result.ExitCode.Should().Be(0, "o ssh-keygen do teste precisa funcionar: {0}", result.Output);
    }

    private async Task CreateKeysAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OpenKey)!);
        await NewKeyAsync("aberta");
        File.Copy(OpenKey, SecondCopy);
        await KeygenAsync("-q", "-p", "-a", "1", "-P", "", "-N", Password, "-f", SecondCopy);
    }

    private void PreparePrograms()
    {
        var mirror = Directory.CreateDirectory(Path.Combine(GitHub.Folder, "espelho")).FullName;
        foreach (var file in Directory.EnumerateFiles("/usr/bin").Where(file => !Hidden.Contains(Path.GetFileName(file), StringComparer.Ordinal)))
        {
            File.CreateSymbolicLink(Path.Combine(mirror, Path.GetFileName(file)), file);
        }

        foreach (var name in Recorded)
        {
            GitHub.AddProgram(name, "programa");
        }

        GitHub.AddProgram("gh", "gh");
        GitHub.AddProgram("sudo", "sudo");
    }

    // O código do app: os workflows de verdade, o programa que está instalado, um arquivo do servidor e uma migration.
    private async Task<(string Path, string? Content)[]> FirstFilesAsync()
    {
        List<(string Path, string? Content)> files =
        [
            ("README.md", "# App\n"),
            ("deploy/compose.yaml", "services: {}\n"),
            ("deploy/antigo.sh", "#!/bin/bash\necho o script que vai mudar de pasta\n"),
            (ProgramInRepository, await File.ReadAllTextAsync(Program, Cancellation)),
            ("src/Modules/Queue/Juker.Modules.Queue/Infrastructure/Persistence/Migrations/20260101000000_Primeira.cs", "// primeira\n"),
        ];
        foreach (var workflow in new[] { FakeGitHubServer.CiFile, Workflow })
        {
            var path = RepositoryPaths.Combine(workflow);
            if (File.Exists(path))
            {
                files.Add((workflow, await File.ReadAllTextAsync(path, Cancellation)));
            }
        }

        return [.. files];
    }
}
