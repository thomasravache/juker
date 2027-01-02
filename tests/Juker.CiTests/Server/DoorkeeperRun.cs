using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Juker.CiTests.Tooling;

namespace Juker.CiTests.Server;

/// <summary>Um pedido ao <c>porteiro</c> e o que ele fez, num contêiner sem rede, com um <c>sudo</c> que só anota e responde.</summary>
/// <param name="ExitCode">Com que código ele saiu.</param>
/// <param name="Output">O que quem pediu recebeu.</param>
/// <param name="Error">O que quem pediu recebeu de erro.</param>
/// <param name="Calls">Cada chamada do <c>sudo</c>, com as palavras dela, sem as opções do próprio <c>sudo</c>.</param>
/// <param name="Invaded">Se algo escrito no pedido foi executado.</param>
internal sealed record DoorkeeperRun(int ExitCode, string Output, string Error, IReadOnlyList<string[]> Calls, bool Invaded)
{
    private const string Image = "ubuntu:24.04@sha256:541f4bc68ba6724c7bbf055e3f8e9fd1be134f690a5521a22e7904249ed82f09";

    /// <summary>Faz os pedidos, um depois do outro, no mesmo contêiner: ligar um por pedido custaria mais que todos eles.</summary>
    public static async Task<IReadOnlyList<DoorkeeperRun>> AskAsync(IReadOnlyCollection<DoorkeeperRequest> requests, CancellationToken cancellationToken)
    {
        var program = RepositoryPaths.Combine("deploy", "servidor", "porteiro.sh");
        File.Exists(program).Should().BeTrue("quem atende a chave do GitHub é o deploy/servidor/porteiro.sh");

        var result = await ProcessRunner.RunAsync(
            "docker",
            [
                "run", "--rm", "--name", $"juker-teste-{RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz", 8)}", "--network", "none",
                "--volume", $"{RepositoryPaths.Combine("tests", "Juker.CiTests", "Server", "FakeDoor")}:/falso:ro",
                "--volume", $"{program}:/original:ro",
                Image, "bash", "-euc",
                "useradd -m -s /bin/bash publicador; install -m 755 /original /usr/local/bin/porteiro; exec perl /falso/pedidos.pl \"$@\"",
                "pedidos", .. requests.Select(Encoded),
            ],
            cancellationToken);

        result.ExitCode.Should().Be(0, "o servidor de mentira precisa funcionar. Tela:\n{0}", result.Output);
        var runs = result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(Parse).ToList();
        runs.Should().HaveSameCount(requests);
        return runs;
    }

    private static string Encoded(DoorkeeperRequest request) => string.Join(
        ',',
        request.Command is null ? "ausente" : Convert.ToHexStringLower(request.Command),
        Convert.ToHexStringLower(Encoding.UTF8.GetBytes(request.Reply)),
        Convert.ToHexStringLower(Encoding.UTF8.GetBytes(request.Noise)),
        request.ReplyCode.ToString(CultureInfo.InvariantCulture));

    private static DoorkeeperRun Parse(string line)
    {
        var fields = line.Split(',');
        var calls = Decoded(fields[3]).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(call => call.Split('\0').SkipWhile(word => word.StartsWith('-')).ToArray());
        return new DoorkeeperRun(int.Parse(fields[0], CultureInfo.InvariantCulture), Decoded(fields[1]), Decoded(fields[2]), [.. calls], fields[4].Length > 0);

        static string Decoded(string field) => Encoding.UTF8.GetString(Convert.FromHexString(field));
    }
}
