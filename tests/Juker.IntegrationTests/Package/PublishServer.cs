using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// Um servidor Ubuntu quase de verdade, para provar a publicação: um contêiner com o Docker, o <c>sshd</c>, o <c>sudo</c> e o
/// <c>git</c> dele mesmo, um repositório no lugar do GitHub e um registro de imagens. Nada que roda nele alcança o Docker, as portas
/// ou os arquivos desta máquina. O contêiner é privilegiado porque roda outro Docker por dentro, e some no fim com tudo o que tem.
/// O que ele faz está em <c>PublishServer/</c>.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class PublishServer : IAsyncDisposable
{
    /// <summary>O commit, a imagem e o estado de antes, para o que o teste roda no servidor.</summary>
    private const string Tools = "set -euo pipefail; source /teste/publicacao true\n";

    private const string Registry = "registry:2@sha256:a3d8aaa63ed8681a604f1dea0aa03f100d5895b6a58ace528858a7b332415373";

    private static readonly string Fixture =
        RepositoryPaths.Combine("tests", "Juker.IntegrationTests", "Package", "PublishServer");

    private readonly string _name = $"juker-teste-{PackageFolder.RandomLetters()}-publicacao";
    private readonly PackageFolder _clone = new();

    private PublishServer()
    {
    }

    /// <summary>O servidor ligado, com o clone do repositório em <c>/codigo/deploy</c> e sem nada do Juker.</summary>
    public static async Task<PublishServer> StartAsync(CancellationToken cancellationToken)
    {
        var server = new PublishServer();
        try
        {
            await server.StartContainerAsync(await BuildImageAsync(cancellationToken), cancellationToken);
            await server.LoadImagesAsync(cancellationToken);
            await server.ShellAsync("/teste/ligar.sh servidor", cancellationToken);
            return server;
        }
        catch
        {
            await server.DisposeAsync();
            throw;
        }
    }

    /// <summary>Roda um comando como root, com o código de saída que ele der.</summary>
    public Task<ScriptResult> RunAsync(string command, CancellationToken cancellationToken, string answers = "") =>
        DockerAsync(["exec", "--interactive", _name, "bash", "-c", command], cancellationToken, Encoding.UTF8.GetBytes(answers));

    /// <summary>
    /// O que um comando mostra, com as funções de <c>PublishServer/publicacao</c> à mão. Ele faz parte do teste: se falhar, o teste não
    /// tem como continuar.
    /// </summary>
    public async Task<string> ShellAsync(string command, CancellationToken cancellationToken)
    {
        var result = await RunAsync(Tools + command, cancellationToken);
        result.ExitCode.Should().Be(0, "'{0}' precisa funcionar. Tela:\n{1}", command, result.Screen);
        return result.Output.TrimEnd('\n');
    }

    /// <summary>As linhas de um comando, sem as vazias.</summary>
    public async Task<string[]> LinesAsync(string command, CancellationToken cancellationToken) =>
        (await ShellAsync(command, cancellationToken)).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Um pedido pela porta que o GitHub usa: a conta que publica, o porteiro e o sudo. Só o SSH fica de fora.</summary>
    public Task<ScriptResult> AskAsync(string request, CancellationToken cancellationToken, string app = "juker") => DockerAsync(
        [
            "exec", "--user", "publicador", "--workdir", "/home/publicador", "--env", "HOME=/home/publicador", "--env", $"SSH_ORIGINAL_COMMAND={request}",
            _name, "/usr/local/bin/porteiro", app,
        ],
        cancellationToken);

    /// <summary>Põe um arquivo desta máquina no servidor.</summary>
    public async Task CopyInAsync(string file, string target, CancellationToken cancellationToken) =>
        Succeeded(await DockerAsync(["cp", "--quiet", file, $"{_name}:{target}"], cancellationToken), $"cp {file}");

    /// <summary>
    /// Um servidor falso do teste, que atende numa porta de <c>127.0.0.1</c> desta máquina, passa a atender no mesmo endereço dentro do
    /// servidor. Depois de uma queda de luz, quem liga a ponta de dentro de novo é o comando <c>abrir_porta</c>.
    /// </summary>
    public async Task<HostDoor> OpenDoorAsync(Uri address, CancellationToken cancellationToken)
    {
        address.Host.Should().Be("127.0.0.1", "o endereço precisa ser o mesmo dos dois lados");
        var door = new HostDoor(Path.Combine(_clone.Elsewhere, $"{address.Port}"), address.Port);
        await ShellAsync($"abrir_porta {address.Port}", cancellationToken);
        return door;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            Succeeded(await DockerAsync(["rm", "--force", "--volumes", _name], CancellationToken.None), "rm");
        }
        finally
        {
            _clone.Dispose();
        }
    }

    // A imagem fica nesta máquina, como as outras que os testes baixam: a etiqueta muda com o Dockerfile.
    private static async Task<string> BuildImageAsync(CancellationToken cancellationToken)
    {
        var recipe = await File.ReadAllBytesAsync(Path.Combine(Fixture, "Dockerfile"), cancellationToken);
        var image = $"juker-teste-servidor:{Convert.ToHexStringLower(SHA256.HashData(recipe))[..12]}";
        if ((await DockerAsync(["image", "inspect", image], cancellationToken)).ExitCode != 0)
        {
            Succeeded(await DockerAsync(["build", "--quiet", "--tag", image, "-"], cancellationToken, recipe), "build");
        }

        return image;
    }

    private async Task StartContainerAsync(string image, CancellationToken cancellationToken)
    {
        // Os volumes sem nome somem com o contêiner: um Docker dentro do outro não guarda imagens no disco dele
        var start = await DockerAsync(
            [
                "run", "--detach", "--init", "--privileged", "--name", _name, "--hostname", "servidor",
                "--volume", "/var/lib/docker", "--volume", "/var/lib/containerd",
                "--volume", $"{Fixture}:/falso/publicacao:ro",
                "--volume", $"{RepositoryPaths.Combine("tests", "Juker.CiTests", "Server", "FakeServer")}:/falso/fonte:ro",
                "--volume", $"{RepositoryPaths.Combine("tests", "Juker.CiTests", "Publishing")}:/falso/computador:ro",
                "--volume", $"{RepositoryPaths.Combine(".github", "workflows")}:/falso/workflows:ro",
                "--volume", $"{_clone.Deploy}:/original:ro",
                "--volume", $"{_clone.Elsewhere}:/portas",
                image, "sleep", "infinity",
            ],
            cancellationToken);
        Succeeded(start, "run");
        Succeeded(await RunAsync("cp -r /falso/publicacao /teste && /teste/ligar.sh docker", cancellationToken), "ligar.sh docker");
    }

    // As imagens que já estão nesta máquina passam direto para o Docker de dentro. A que falta, ele baixa.
    private async Task LoadImagesAsync(CancellationToken cancellationToken)
    {
        var files = (string[])[Path.Combine(_clone.Deploy, "compose.yaml"), Path.Combine(_clone.Deploy, "entrada", "compose.yaml")];
        var used = files.SelectMany(File.ReadAllLines).Select(line => line.Trim())
            .Where(line => line.StartsWith("image: ", StringComparison.Ordinal) && !line.Contains('$', StringComparison.Ordinal))
            .Select(line => line["image: ".Length..]).Append(Registry).Distinct(StringComparer.Ordinal).ToList();
        foreach (var image in used)
        {
            // Pelo código, a imagem chega sem nome: o nome vem depois
            var load = await ChildProcess.RunAsync(
                "bash",
                ["-c", "docker image inspect \"$1\" > /dev/null 2>&1 || exit 0; set -o pipefail; docker save \"$1\" | docker exec --interactive \"$2\" docker load", "bash", image, _name],
                Path.GetTempPath(),
                cancellationToken);
            Succeeded(load, $"load {image}");
            var (name, digest) = image.Split('@') is [var tag, var code] ? (tag, code) : (image, "");
            Succeeded(
                await RunAsync(
                    $"docker image inspect '{image}' > /dev/null 2>&1 || docker tag '{digest}' '{name}' 2> /dev/null || true; "
                    + $"docker image inspect '{image}' > /dev/null 2>&1 || docker pull --quiet '{image}'",
                    cancellationToken),
                $"image {image}");
        }

        var caddy = used.Single(image => image.StartsWith("caddy:", StringComparison.Ordinal));
        Succeeded(
            await RunAsync($"echo '{Registry}' > /teste/imagem-do-registro; echo '{caddy}' > /teste/imagem-do-caddy", cancellationToken), "imagens");
    }

    private static Task<ScriptResult> DockerAsync(string[] arguments, CancellationToken cancellationToken, byte[]? input = null) =>
        ChildProcess.RunAsync("docker", arguments, Path.GetTempPath(), cancellationToken, input);

    private static ScriptResult Succeeded(ScriptResult result, string command) => result.ExitCode == 0
        ? result
        : throw new InvalidOperationException($"{command} terminou com {result.ExitCode}:\n{result.Screen}");
}
