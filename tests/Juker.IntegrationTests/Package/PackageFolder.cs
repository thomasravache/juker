using System.Security.Cryptography;
using System.Text;
using Juker.IntegrationTests.Tooling;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Uma cópia da pasta <c>deploy/</c> num lugar temporário, com um projeto só dela no Docker. O <c>.env</c> e as cópias de quem
/// já usa o pacote nesta máquina não vêm junto.
/// </summary>
internal sealed class PackageFolder : IDisposable
{
    /// <summary>O contato dos testes, com tudo o que atrapalha num <c>.env</c>: espaço, <c>#</c>, <c>&amp;</c> e <c>$</c>.</summary>
    public const string Contact = "bar@exemplo.com / #2 & $HOME";

    private readonly string _root = Directory.CreateTempSubdirectory("juker-pacote-").FullName;

    public PackageFolder()
    {
        Deploy = Path.Combine(_root, "deploy");
        Elsewhere = Path.Combine(_root, "outra");
        Directory.CreateDirectory(Elsewhere);
        Copy(new DirectoryInfo(RepositoryPaths.Combine("deploy")), Deploy);
    }

    public string Project { get; } = $"juker-teste-{RandomLetters()}";

    /// <summary>A pasta do pacote.</summary>
    public string Deploy { get; }

    /// <summary>Outra pasta, ao lado do pacote: os scripts são chamados daqui, porque funcionam de qualquer lugar.</summary>
    public string Elsewhere { get; }

    public string Backups => Path.Combine(Deploy, "copias");

    public string EnvFile => Path.Combine(Deploy, ".env");

    public static string RandomLetters() => RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz", 8);

    /// <summary>
    /// Roda o script do jeito da pessoa: pelo próprio arquivo, que precisa ser executável. O <paramref name="whileRunning"/>
    /// recebe o número do processo do script e roda antes de esperar o fim dele.
    /// </summary>
    public Task<ScriptResult> RunAsync(
        string script,
        IEnumerable<string> arguments,
        CancellationToken cancellationToken,
        string answers = "",
        string? from = null,
        IReadOnlyDictionary<string, string>? environment = null,
        Func<int, Task>? whileRunning = null) =>
        ChildProcess.RunAsync(
            "bash",
            ["-c", ChildProcess.OwnGroup, "bash", Path.Combine(Deploy, script), .. arguments],
            from ?? Elsewhere,
            cancellationToken,
            Encoding.UTF8.GetBytes(answers),
            WithProject(environment),
            whileRunning);

    public Task<ScriptResult> PrepareAsync(string address, string contact, CancellationToken cancellationToken) =>
        RunAsync("preparar.sh", [], cancellationToken, $"{address}\n{contact}\n");

    public Task<ScriptResult> ComposeAsync(
        IEnumerable<string> arguments,
        CancellationToken cancellationToken,
        byte[]? input = null,
        IReadOnlyDictionary<string, string>? environment = null) =>
        ChildProcess.RunAsync("docker", ["compose", .. arguments], Deploy, cancellationToken, input, WithProject(environment));

    /// <summary>O valor de uma variável do <c>.env</c>, sem as aspas, ou nulo.</summary>
    public string? Variable(string name) => EnvLines()
        .Where(line => line.StartsWith($"{name}=", StringComparison.Ordinal))
        .Select(line => line[(name.Length + 1)..].Trim('\'', '"'))
        .LastOrDefault();

    /// <summary>Preenche uma variável do <c>.env</c> como a pessoa faria: na linha dela, ou numa linha nova.</summary>
    public void SetVariable(string name, string value)
    {
        var lines = EnvLines().Where(line => !line.StartsWith($"{name}=", StringComparison.Ordinal)).Append($"{name}={value}");
        File.WriteAllLines(EnvFile, lines);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // O .env e o que mais os scripts guardarem com um ponto na frente são de quem usa o pacote aqui.
    private static bool IsLocal(string name) =>
        string.Equals(name, "copias", StringComparison.Ordinal)
        || (name.StartsWith('.') && !string.Equals(name, ".env.exemplo", StringComparison.Ordinal));

    private static void Copy(DirectoryInfo source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var entry in source.EnumerateFileSystemInfos().Where(entry => !IsLocal(entry.Name)))
        {
            var copy = Path.Combine(target, entry.Name);
            if (entry is DirectoryInfo directory)
            {
                Copy(directory, copy);
            }
            else
            {
                File.Copy(entry.FullName, copy);
            }
        }
    }

    private string[] EnvLines() => File.Exists(EnvFile) ? File.ReadAllLines(EnvFile) : [];

    private Dictionary<string, string> WithProject(IReadOnlyDictionary<string, string>? environment) =>
        new(environment ?? new Dictionary<string, string>(StringComparer.Ordinal), StringComparer.Ordinal)
        {
            ["COMPOSE_PROJECT_NAME"] = Project,
        };
}
