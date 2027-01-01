using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Server;

/// <summary>
/// Um script de <c>deploy/</c> rodado num servidor de mentira: um contêiner Ubuntu sem rede, que se apaga no fim, com os comandos
/// falsos de <c>Server/FakeServer</c> no <c>PATH</c>. É um contêiner porque os scripts olham arquivos de <c>/etc</c>, contas e
/// <c>/srv/apps</c>, que são fixos.
/// </summary>
/// <param name="ExitCode">Com que código o script saiu.</param>
/// <param name="Output">O que ele mostrou, sem os erros.</param>
/// <param name="Error">O que ele mostrou de erro.</param>
/// <param name="Changed">As linhas do retrato do servidor que ele mudou, ou vazio.</param>
/// <param name="After">O que os comandos de conferência, rodados depois dele, mostraram.</param>
internal sealed record FakeServerRun(int ExitCode, string Output, string Error, string Changed, string After)
{
    /// <summary>A imagem do servidor, a 24.04, fixada.</summary>
    private const string Image = "ubuntu:24.04@sha256:541f4bc68ba6724c7bbf055e3f8e9fd1be134f690a5521a22e7904249ed82f09";

    private const string Mark = "=====";

    private const string Run = $$"""
        set -euo pipefail
        bash /falso/fonte/servidor.sh certo
        eval "$1" > /dev/null
        retrato > /tmp/antes
        cd /
        codigo=0
        eval "$2" > /tmp/saida 2> /tmp/erro || codigo=$?
        retrato > /tmp/depois
        cat /tmp/saida
        printf '\n{{Mark}}\n'; cat /tmp/erro
        printf '\n{{Mark}}\n'; diff /tmp/antes /tmp/depois || true
        printf '\n{{Mark}}\n'; eval "$3"
        printf '\n{{Mark}}\n%s' "$codigo"
        """;

    public string Screen => $"{Output}\n{Error}";

    /// <param name="arrange">Comandos que mudam o servidor certo antes do script.</param>
    /// <param name="act">A linha que roda o script, que está em <c>/codigo/deploy</c>.</param>
    /// <param name="inspect">Comandos que mostram o que interessa depois dele.</param>
    public static async Task<FakeServerRun> RunAsync(string arrange, string act, string inspect = "true")
    {
        var result = await ProcessRunner.RunAsync(
            "docker",
            [
                "run", "--rm", "--name", $"juker-teste-{RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz", 8)}", "--network", "none",
                "--volume", $"{RepositoryPaths.Combine("tests", "Juker.CiTests", "Server", "FakeServer")}:/falso/fonte:ro",
                "--volume", $"{RepositoryPaths.Combine("deploy")}:/codigo/deploy:ro",
                "--volume", $"{DockerProgram()}:/falso/docker:ro",
                Image, "bash", "-c", Run, "servidor", arrange, act, inspect,
            ],
            TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, "o servidor de mentira precisa funcionar. Tela:\n{0}", result.Output);
        var parts = Regex.Split(result.StandardOutput, $"\n{Mark}\n", RegexOptions.None, TimeSpan.FromSeconds(1));
        return new FakeServerRun(int.Parse(parts[4], System.Globalization.CultureInfo.InvariantCulture), parts[0], parts[1], parts[2], parts[3]);
    }

    // A linha de comando do Docker desta máquina, que também roda no Ubuntu do contêiner.
    private static string DockerProgram()
    {
        var found = Environment.GetEnvironmentVariable("PATH")!.Split(Path.PathSeparator)
            .Select(folder => Path.Combine(folder, "docker"))
            .First(File.Exists);
        return File.ResolveLinkTarget(found, returnFinalTarget: true)?.FullName ?? found;
    }
}
