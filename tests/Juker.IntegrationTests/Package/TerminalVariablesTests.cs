using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O Compose prefere a variável exportada no terminal à do <c>.env</c>. Um <c>docker</c> falso, que só anota o que recebeu,
/// mostra se alguma passou: nada sobe.
/// </summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class TerminalVariablesTests
{
    private const string FromTerminal = "veio-do-terminal";

    // Uma linha por chamada e, abaixo dela, as variáveis que o Compose usaria no lugar das do .env.
    private const string FakeDocker = $"""
        #!/usr/bin/env bash
        printf 'docker %s\n' "$*" >> "$0.log"
        env | grep -F '{FromTerminal}' >> "$0.log"
        exit 0

        """;

    [Theory]
    [InlineData("atualizar.sh", "juker:nova")]
    [InlineData("restaurar.sh", "copia.dump")]
    [Trait("Spec", "SPEC-0035:IT-03")]
    [Trait("Spec", "SPEC-0035:IT-08")]
    public async Task Nenhuma_variavel_do_terminal_vale_mais_que_a_do_env(string script, string argument)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um pacote que nunca subiu, com o .env do preparar.sh
        using var folder = new PackageFolder();
        var preparation = await folder.PrepareAsync("juker.meubar.com.br", PackageFolder.Contact, cancellationToken);
        preparation.ExitCode.Should().Be(0, "o preparar.sh precisa criar o .env. Tela:\n{0}", preparation.Screen);
        await File.WriteAllTextAsync(Path.Combine(folder.Elsewhere, "copia.dump"), "qualquer", cancellationToken);
        var docker = Path.Combine(Directory.CreateDirectory(Path.Combine(folder.Elsewhere, "bin")).FullName, "docker");
        await File.WriteAllTextAsync(docker, FakeDocker, cancellationToken);
        File.SetUnixFileMode(docker, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        // E um terminal com todas as variáveis do .env.exemplo exportadas: uma nova já entra aqui sozinha
        var environment = (await File.ReadAllLinesAsync(Path.Combine(folder.Deploy, ".env.exemplo"), cancellationToken))
            .Where(line => line.Contains('=', StringComparison.Ordinal) && !line.StartsWith('#'))
            .ToDictionary(line => line.Split('=')[0], _ => FromTerminal, StringComparer.Ordinal);
        environment.Keys.Should().Contain(["JUKER_DB_PASSWORD", "JUKER_DOMAIN"]);
        environment["PATH"] = $"{Path.GetDirectoryName(docker)}:{Environment.GetEnvironmentVariable("PATH")}";

        // Quando o script roda até o fim
        var result = await folder.RunAsync(script, [argument], cancellationToken, answers: "RESTAURAR\n", environment: environment);
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);

        // Então o Compose sobe o pacote sem receber nenhuma delas
        var calls = await File.ReadAllLinesAsync($"{docker}.log", cancellationToken);
        calls.Should().Contain("docker compose up -d");
        calls.Where(line => line.Contains(FromTerminal, StringComparison.Ordinal)).Distinct(StringComparer.Ordinal)
            .Should().BeEmpty("no {0} vale o que está no .env", script);
    }
}
