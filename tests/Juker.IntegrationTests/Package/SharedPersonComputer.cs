using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O computador de quem cuida do Juker: um contêiner Ubuntu com o systemd de verdade no comando, o <c>age</c> e o <c>curl</c> dele. Cada
/// teste usa uma conta própria, com pasta pessoal e tarefas agendadas só dela. Liga no primeiro teste, para a falha sair como asserção.
/// </summary>
/// <remarks>
/// O contêiner não é privilegiado: ele tem só o que o systemd precisa para cuidar dos próprios processos, e as configurações do núcleo
/// desta máquina continuam só para leitura nele.
/// </remarks>
[UnsupportedOSPlatform("windows")]
public sealed class SharedPersonComputer : IAsyncLifetime
{
    private static readonly string Recipe = RepositoryPaths.Combine("tests", "Juker.IntegrationTests", "Package", "PersonComputer", "Dockerfile");

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);

    private readonly string _name = $"juker-teste-{PackageFolder.RandomLetters()}-computador";
    private readonly PackageFolder _clone = new();
    private Task? _start;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        try
        {
            // Sem o contêiner, o -f não reclama
            Succeeded(await DockerAsync(["rm", "--force", "--volumes", _name], CancellationToken.None), "rm");
        }
        finally
        {
            _clone.Dispose();
        }
    }

    internal Task ReadyAsync() => _start ??= StartAsync();

    /// <summary>Roda um comando como root, com o código de saída que ele der.</summary>
    internal Task<ScriptResult> RunAsync(string command, CancellationToken cancellationToken, byte[]? input = null) =>
        DockerAsync(["exec", "--interactive", _name, "bash", "-c", command], cancellationToken, input);

    /// <summary>O que um comando do root mostra. Ele faz parte do teste: se falhar, o teste não tem como continuar.</summary>
    internal async Task<string> ShellAsync(string command, CancellationToken cancellationToken, byte[]? input = null) =>
        Succeeded(await RunAsync(command, cancellationToken, input), command).Output.TrimEnd('\n');

    /// <summary>Roda um programa como uma conta comum, na pasta pessoal dela e com o ambiente dela.</summary>
    internal Task<ScriptResult> RunAsAsync(
        string user, IReadOnlyDictionary<string, string> environment, IEnumerable<string> command, CancellationToken cancellationToken, byte[]? input = null) =>
        DockerAsync(
            [
                "exec", "--interactive", "--user", user, "--workdir", environment["HOME"],
                .. environment.SelectMany(pair => (string[])["--env", $"{pair.Key}={pair.Value}"]), _name, .. command,
            ],
            cancellationToken,
            input);

    /// <summary>Um comando num contêiner novo desta imagem, sem rede e sem o systemd rodando, que some em seguida.</summary>
    internal static async Task<ScriptResult> RunApartAsync(string command, CancellationToken cancellationToken, string input = "") =>
        await DockerAsync(
            ["run", "--rm", "--interactive", "--network", "none", await BuildImageAsync(), "bash", "-c", command],
            cancellationToken,
            Encoding.UTF8.GetBytes(input));

    private async Task StartAsync()
    {
        // Sem ele, o resto não prova nada
        File.Exists(RepositoryPaths.Combine("deploy", "servidor", "buscar-copias.sh")).Should().BeTrue("quem busca as cópias é o deploy/servidor/buscar-copias.sh");

        var image = await BuildImageAsync();
        var start = await DockerAsync(
            [
                "run", "--detach", "--name", _name, "--hostname", "computador", "--cgroupns", "private", "--cap-add", "SYS_ADMIN",
                "--security-opt", "apparmor=unconfined", "--security-opt", "seccomp=unconfined", "--tmpfs", "/run", "--stop-signal", "SIGRTMIN+3",
                "--volume", $"{RepositoryPaths.Combine("tests", "Juker.CiTests", "Publishing", "Computer")}:/falso:ro",
                "--volume", $"{_clone.Deploy}:/codigo/deploy:ro",
                image, "sh", "-c", "mount -o remount,rw /sys/fs/cgroup && exec /lib/systemd/systemd",
            ],
            CancellationToken.None);
        Succeeded(start, "run");
        await Eventually.UntilAsync(
            "o systemd do computador de pé",
            async () => (await RunAsync("systemctl is-system-running", CancellationToken.None)).Output.Trim() is "running" or "degraded",
            StartTimeout,
            CancellationToken.None);
    }

    // A imagem fica nesta máquina, como as outras que os testes baixam: a etiqueta muda com o Dockerfile.
    private static async Task<string> BuildImageAsync()
    {
        var recipe = await File.ReadAllBytesAsync(Recipe);
        var image = $"juker-teste-computador:{Convert.ToHexStringLower(SHA256.HashData(recipe))[..12]}";
        if ((await DockerAsync(["image", "inspect", image], CancellationToken.None)).ExitCode != 0)
        {
            Succeeded(await DockerAsync(["build", "--quiet", "--tag", image, "-"], CancellationToken.None, recipe), "build");
        }

        return image;
    }

    private static Task<ScriptResult> DockerAsync(string[] arguments, CancellationToken cancellationToken, byte[]? input = null) =>
        ChildProcess.RunAsync("docker", arguments, Path.GetTempPath(), cancellationToken, input);

    private static ScriptResult Succeeded(ScriptResult result, string command)
    {
        result.ExitCode.Should().Be(0, "'{0}' precisa funcionar. Tela:\n{1}", command, result.Screen);
        return result;
    }
}
