using System.Runtime.Versioning;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Um servidor de mentira: um contêiner Ubuntu sem rede, com os comandos falsos de <c>tests/Juker.CiTests/Server/FakeServer</c> no
/// <c>PATH</c> e o Caddy de verdade, tirado da imagem da entrada, no papel do contêiner dela.
/// O clone do repositório está em <c>/codigo</c>, só para ler. Ao ser descartado, o contêiner é apagado.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class UbuntuServer : IAsyncDisposable
{
    private const string Image = "ubuntu:24.04@sha256:541f4bc68ba6724c7bbf055e3f8e9fd1be134f690a5521a22e7904249ed82f09";

    private readonly string _name = $"juker-teste-{PackageFolder.RandomLetters()}-servidor";
    private readonly PackageFolder _clone = new();

    private UbuntuServer()
    {
    }

    /// <summary>A pasta <c>deploy/</c> do clone que o servidor enxerga. Mudar um arquivo aqui é como dar um <c>git pull</c> lá.</summary>
    public string Clone => _clone.Deploy;

    /// <param name="world"><c>limpo</c> ou <c>em-uso</c>: ver o <c>servidor.sh</c>.</param>
    public static async Task<UbuntuServer> StartAsync(string world, CancellationToken cancellationToken)
    {
        var server = new UbuntuServer();
        try
        {
            var caddy = await server.TakeCaddyAsync(cancellationToken);
            var start = await DockerAsync(
                [
                    "run", "--detach", "--init", "--name", server._name, "--network", "none",
                    "--volume", $"{RepositoryPaths.Combine("tests", "Juker.CiTests", "Server", "FakeServer")}:/falso/fonte:ro",
                    "--volume", $"{server.Clone}:/codigo/deploy:ro",
                    "--volume", $"{DockerProgram()}:/falso/docker:ro",
                    "--volume", $"{caddy}:/falso/caddy:ro",
                    Image, "sleep", "infinity",
                ],
                cancellationToken);
            start.ExitCode.Should().Be(0, "o contêiner precisa subir. Tela:\n{0}", start.Screen);
            await server.ShellAsync($"bash /falso/fonte/servidor.sh {world}", cancellationToken);
            return server;
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    /// <summary>Roda um comando como root. Com ele dá para responder ao que um script pergunta.</summary>
    public Task<ScriptResult> RunAsync(string command, CancellationToken cancellationToken, string answers = "") =>
        ChildProcess.RunAsync(
            "docker", ["exec", "--interactive", _name, "bash", "-c", command], _clone.Elsewhere, cancellationToken, Encoding.UTF8.GetBytes(answers));

    /// <summary>O que um comando mostra. Ele faz parte do teste, e não do script: se falhar, o teste não tem como continuar.</summary>
    public async Task<string> ShellAsync(string command, CancellationToken cancellationToken)
    {
        var result = await RunAsync(command, cancellationToken);
        result.ExitCode.Should().Be(0, "'{0}' precisa funcionar. Tela:\n{1}", command, result.Screen);
        return result.Output.TrimEnd('\n');
    }

    /// <summary>As linhas de um comando, sem as vazias.</summary>
    public async Task<string[]> LinesAsync(string command, CancellationToken cancellationToken) =>
        (await ShellAsync(command, cancellationToken)).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Como o servidor está: dois retratos iguais são um servidor em que nada mudou.</summary>
    public Task<string[]> SnapshotAsync(CancellationToken cancellationToken) => LinesAsync("retrato", cancellationToken);

    /// <summary>Traz uma pasta do servidor para esta máquina.</summary>
    public async Task CopyAsync(string folder, string target, CancellationToken cancellationToken)
    {
        var copy = await DockerAsync(["cp", "--quiet", $"{_name}:{folder}", target], cancellationToken);
        copy.ExitCode.Should().Be(0, "a pasta {0} precisa vir. Tela:\n{1}", folder, copy.Screen);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            // Sem o contêiner, o -f não reclama.
            var remove = await DockerAsync(["rm", "--force", "--volumes", _name], CancellationToken.None);
            remove.ExitCode.Should().Be(0, "o contêiner do teste precisa sumir. Tela:\n{0}", remove.Screen);
        }
        finally
        {
            _clone.Dispose();
        }
    }

    // O programa do Caddy, de um contêiner que nunca roda.
    private async Task<string> TakeCaddyAsync(CancellationToken cancellationToken)
    {
        var image = (await File.ReadAllLinesAsync(Path.Combine(Clone, "compose.yaml"), cancellationToken))
            .Select(line => line.Trim())
            .Single(line => line.StartsWith("image: caddy:", StringComparison.Ordinal))["image: ".Length..];
        var program = Path.Combine(_clone.Elsewhere, "caddy");
        var source = $"{_name}-caddy";
        try
        {
            var create = await DockerAsync(["create", "--name", source, image], cancellationToken);
            create.ExitCode.Should().Be(0, "a imagem do Caddy precisa estar aqui. Tela:\n{0}", create.Screen);
            var copy = await DockerAsync(["cp", "--quiet", $"{source}:/usr/bin/caddy", program], cancellationToken);
            copy.ExitCode.Should().Be(0, "o Caddy precisa vir. Tela:\n{0}", copy.Screen);
        }
        finally
        {
            await DockerAsync(["rm", "--force", "--volumes", source], CancellationToken.None);
        }

        return program;
    }

    private static Task<ScriptResult> DockerAsync(string[] arguments, CancellationToken cancellationToken) =>
        ChildProcess.RunAsync("docker", arguments, Path.GetTempPath(), cancellationToken);

    // A linha de comando do Docker desta máquina, que também roda no Ubuntu do contêiner.
    internal static string DockerProgram()
    {
        var found = Environment.GetEnvironmentVariable("PATH")!.Split(Path.PathSeparator)
            .Select(folder => Path.Combine(folder, "docker"))
            .First(File.Exists);
        return File.ResolveLinkTarget(found, returnFinalTarget: true)?.FullName ?? found;
    }
}
