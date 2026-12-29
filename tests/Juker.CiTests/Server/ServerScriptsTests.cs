using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.CiTests.Tooling;
using Xunit;

namespace Juker.CiTests.Server;

/// <summary>Os scripts de <c>deploy/servidor/</c>, lidos do repositório.</summary>
[Trait("Category", "Unit")]
[UnsupportedOSPlatform("windows")]
public sealed class ServerScriptsTests
{
    private static readonly string[] Dangerous = ["down -v", "--volumes", "volume rm", "image rm", "prune"];

    [Theory]
    [InlineData("publicar.sh")]
    [InlineData("copia-diaria.sh")]
    [InlineData("baixar-copia.sh")]
    [Trait("Spec", "SPEC-0006:UT-03")]
    public async Task Script_do_servidor_e_executavel_valido_e_nao_apaga_volume_nem_imagem(string name)
    {
        var script = RepositoryPaths.Combine("deploy", "servidor", name);
        File.Exists(script).Should().BeTrue("o {0} vai no repositório", name);

        File.GetUnixFileMode(script).Should().HaveFlag(UnixFileMode.UserExecute, "o {0} é chamado pelo próprio arquivo", name);
        var syntax = await ProcessRunner.RunAsync("bash", ["-n", script], TestContext.Current.CancellationToken);
        syntax.ExitCode.Should().Be(0, "o {0} precisa ser Bash válido: {1}", name, syntax.Output);
        (await File.ReadAllTextAsync(script, TestContext.Current.CancellationToken)).Should().NotContainAny(Dangerous);
    }
}
