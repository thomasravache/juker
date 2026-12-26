using System.Globalization;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O ensaio contra o pacote que vai para o bar (SPEC-0036): a jornada curta, o peso e a rapidez, cada um num bar próprio e num
/// <c>dotnet test</c> aninhado.
/// </summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed partial class RehearsalTests(LocalhostPackage shared) : IClassFixture<LocalhostPackage>
{
    private const int TestTimeoutMilliseconds = 600_000;

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0036:IT-03")]
    public async Task Jornada_curta_passa_no_pacote_em_https()
    {
        // O cookie __Host-juker-cliente é conferido pela própria jornada, no celular
        await RunAsync("SPEC-0036:E2E-03", TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0036:IT-04")]
    public async Task Entrada_e_JavaScript_do_cliente_cabem_no_limite_e_a_saida_traz_os_numeros()
    {
        var output = await RunAsync("SPEC-0036:IT-04", TestContext.Current.CancellationToken);

        BytesOf(EntryWeight(), output).Should().BeInRange(1, 133_120);
        BytesOf(ScriptWeight(), output).Should().BeInRange(1, 35_840);
        BytesOf(FragmentWeight(), output).Should().BePositive();
    }

    [Fact(Timeout = TestTimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0036:IT-05")]
    public async Task Tempo_ate_a_entrada_responder_sai_com_a_mediana_e_a_meta()
    {
        var output = await RunAsync("SPEC-0036:IT-05", TestContext.Current.CancellationToken);

        TimeToAnswer().Matches(output).Should().ContainSingle();
    }

    private static int BytesOf(Regex measure, string output) =>
        int.Parse(measure.Matches(output).Should().ContainSingle().Which.Groups["bytes"].Value, CultureInfo.InvariantCulture);

    /// <summary>
    /// Roda os testes desta tag contra o pacote, num bar novo, e confere que foi um só e que ele passou. Todo projeto de teste aceita
    /// terminar com zero testes: o código de saída sozinho não prova nada.
    /// </summary>
    private async Task<string> RunAsync(string testId, CancellationToken cancellationToken)
    {
        var package = await shared.OnAirAsync(cancellationToken);
        var venue = await PackageVenue.CreateAsync(package, cancellationToken);

        var result = await NestedRehearsal.RunAsync(testId, package, venue, cancellationToken);

        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        Summary().Matches(result.Output).Select(line => line.Value.Trim()).Should().Equal(
            ["total: 1", "failed: 0", "succeeded: 1", "skipped: 0"], "a tela mostrou:\n{0}", result.Screen);

        // Os números vão para a saída deste teste também, de onde o Relatório de Entrega os tira
        foreach (Match measure in Measures().Matches(result.Output))
        {
            TestContext.Current.TestOutputHelper!.WriteLine(measure.Value.Trim());
        }

        return result.Output;
    }

    [GeneratedRegex(@"^\s*(total|failed|succeeded|skipped): \d+\s*$", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Summary();

    [GeneratedRegex(@"^.*(bytes|meta 3 s).*$", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Measures();

    [GeneratedRegex(@"Peso da entrada: (?<bytes>\d+) bytes \(limite 133120\)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EntryWeight();

    [GeneratedRegex(@"JavaScript do cliente: (?<bytes>\d+) bytes \(limite 35840\)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ScriptWeight();

    [GeneratedRegex(@"Trecho da Fila com 3 pedidos: (?<bytes>\d+) bytes", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FragmentWeight();

    [GeneratedRegex(@"Tempo até responder: (\d+,\d\d s( / )?){3}; mediana \d+,\d\d s; meta 3 s", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TimeToAnswer();
}
