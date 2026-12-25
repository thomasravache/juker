using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Harness;

[Trait("Category", "E2E")]
public sealed class AdminCommandTests(AspireAppFixture app) : IClassFixture<AspireAppFixture>
{
    [Fact]
    [Trait("Spec", "SPEC-0034:IT-08")]
    public async Task Comando_de_administracao_roda_dentro_do_servidor_do_E2E()
    {
        // Quando o teste pede a ajuda, então ela volta em Output
        var help = await app.Control.RunAdminAsync(["--help"]);
        help.ExitCode.Should().Be(0);
        help.Output.Should().Contain("--help");
        help.Error.Should().BeEmpty();

        // E um comando que não existe volta com 1 e o erro em Error
        var unknown = await app.Control.RunAdminAsync(["nada"]);
        unknown.ExitCode.Should().Be(1);
        unknown.Output.Should().BeEmpty();
        unknown.Error.Should().NotBeNullOrWhiteSpace();
    }
}
