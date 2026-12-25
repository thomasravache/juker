using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Testing;

/// <summary>
/// SPEC-0025:CT-01 — os comandos <c>test_e2e</c>/<c>smoke_test</c> do <c>sdd-config.yml</c>, consumidos pela SPEC-0005 e
/// por todas as specs com E2E.
/// </summary>
[Trait("Category", "Integration")]
public sealed partial class TestKitE2EContractTests
{
    // Comandos do contrato (SPEC-0025, seção 6)
    private const string TestE2ECommand = "dotnet test --project tests/Juker.E2ETests -c Release";
    private const string SmokeTestCommand = "dotnet test --project tests/Juker.E2ETests -c Release --filter-trait \"Category=Smoke\"";

    [Fact]
    [Trait("Spec", "SPEC-0025:CT-01")]
    public void Comandos_test_e2e_e_smoke_test_do_sdd_config_batem_com_o_contrato()
    {
        // Dado o docs/specs/sdd-config.yml, quando os comandos de E2E são lidos, então são os do contrato
        ReadCommand("test_e2e").Should().Be(TestE2ECommand);
        ReadCommand("smoke_test").Should().Be(SmokeTestCommand);
    }

    // Como o SddCommands, mas aceitando dígitos na chave (test_e2e): o valor entre aspas, sem o comentário da linha.
    private static string? ReadCommand(string key) =>
        File.ReadLines(RepositoryPaths.Combine("docs", "specs", "sdd-config.yml"))
            .Select(line => CommandLine().Match(line))
            .Where(match => match.Success && string.Equals(match.Groups["key"].Value, key, StringComparison.Ordinal))
            .Select(match => match.Groups["value"].Value.Replace("\\\"", "\"", StringComparison.Ordinal))
            .FirstOrDefault();

    [GeneratedRegex("""^(?<key>[a-z0-9_]+):\s*"(?<value>(?:[^"\\]|\\.)*)"(?:\s*#.*)?$""", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex CommandLine();
}
