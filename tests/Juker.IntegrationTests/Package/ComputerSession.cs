using AwesomeAssertions;

namespace Juker.IntegrationTests.Package;

/// <summary>Como terminou o <c>buscar-copias.sh</c>.</summary>
/// <param name="Screen">Tudo o que apareceu, também o que a pessoa digitou, se o terminal mostrou.</param>
/// <param name="Asked">As perguntas respondidas, na ordem, pelo <see cref="ComputerReply.When"/>.</param>
internal sealed record ComputerSession(int ExitCode, string Screen, IReadOnlyList<string> Asked)
{
    public void ShouldSucceed() => ExitCode.Should().Be(0, "a tela mostrou:\n{0}", Screen);

    public void ShouldFail() => ExitCode.Should().NotBe(0, "a tela mostrou:\n{0}", Screen);
}
