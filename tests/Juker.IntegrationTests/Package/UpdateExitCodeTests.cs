using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>A saída do <c>atualizar.sh</c>, que é por onde o <c>publicar-app</c> sabe o que ficou no ar.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class UpdateExitCodeTests
{
    private const int PreviousIsBack = 3;
    private const int NoneIsReady = 4;
    private const int NothingChanged = 1;

    private static readonly Dictionary<string, string> ShortWait = new(StringComparer.Ordinal) { ["JUKER_WAIT_SECONDS"] = "1" };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("a nova não sobe", "juker:ruim|*wget*", PreviousIsBack)]
    [InlineData("o Compose falha com a nova", "juker:nova|compose up -d", PreviousIsBack)]
    [InlineData("nenhuma das duas sobe", "*|*wget*", NoneIsReady)]
    [InlineData("a cópia falha", "*pg_dump*", NothingChanged)]
    [InlineData("a imagem não está aqui", "*image inspect*", NothingChanged)]
    [InlineData("tudo certo", "nada", 0)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Saida_diz_quem_ficou_no_ar(string what, string failure, int expected)
    {
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        package.FailWhen(failure);

        var result = await package.RunAsync("atualizar.sh", [what is "a nova não sobe" ? "juker:ruim" : "juker:nova"], Cancellation, environment: ShortWait);

        result.ExitCode.Should().Be(expected, "{0}. Tela:\n{1}", what, result.Screen);
        package.Image.Should().Be(expected is 0 ? "juker:nova" : "juker:boa");
    }

    [Fact]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Primeira_instalacao_que_nao_fica_pronta_sai_com_4()
    {
        using var package = new SimulatedPackage();

        var result = await package.RunAsync("atualizar.sh", ["juker:ruim"], Cancellation, environment: ShortWait);

        result.ExitCode.Should().Be(NoneIsReady, "não há nenhuma no ar. Tela:\n{0}", result.Screen);
    }

    [Theory]
    [InlineData(false, PreviousIsBack)]
    [InlineData(true, NoneIsReady)]
    [Trait("Spec", "SPEC-0060:IT-02")]
    public async Task Interrompido_no_meio_a_saida_tambem_diz_quem_ficou(bool previousIsBroken, int expected)
    {
        // Dado uma atualização parada na espera pela nova
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        package.FailWhen(previousIsBroken ? "*|*wget*" : "juker:ruim|*wget*");
        var asking = package.StopAt("juker:ruim|*wget*");

        var result = await package.RunAsync(
            "atualizar.sh",
            ["juker:ruim"],
            Cancellation,
            async script =>
            {
                await package.ArrivedAsync(asking, Cancellation);
                await ChildProcess.SignalGroupAsync("TERM", script, Cancellation);
            },
            ShortWait);

        result.ExitCode.Should().Be(expected, "a tela mostrou:\n{0}", result.Screen);
        package.Image.Should().Be("juker:boa");
    }
}
