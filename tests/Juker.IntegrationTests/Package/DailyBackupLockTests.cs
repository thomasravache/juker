using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Alerts;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>A cópia das 04:30 passa pela mesma trava dos outros comandos do Juker.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class DailyBackupLockTests
{
    private const string Busy = "Outro comando do Juker está rodando nesta pasta. Espere ele terminar e tente de novo.";
    private const string Daily = "servidor/copia-diaria.sh";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-03")]
    public async Task Copia_da_madrugada_no_meio_de_uma_atualizacao_e_recusada_e_avisa()
    {
        // Dado uma atualização parada no meio
        await using var inbox = await AlertInbox.StartAsync();
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        package.Folder.SetVariable("JUKER_ALERTS_URL", inbox.Address.AbsoluteUri);
        var stop = package.StopAt("*pg_dump*");

        // Quando chega a hora da cópia
        ScriptResult? refused = null;
        var update = await package.RunAsync("atualizar.sh", ["juker:nova"], Cancellation, async _ =>
        {
            await package.ArrivedAsync(stop, Cancellation);
            refused = await package.RunAsync(Daily, [], Cancellation);
            SimulatedPackage.Release(stop);
        });

        // Então ela não roda por cima, a falha é avisada, e a atualização termina
        refused!.Error.Should().Contain(Busy);
        refused.ExitCode.Should().Be(1);
        inbox.Texts.Should().Equal("A cópia de segurança do Juker falhou.");
        update.ExitCode.Should().Be(0, "a atualização continua. Tela:\n{0}", update.Screen);
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-03")]
    public async Task Atualizacao_no_meio_da_copia_da_madrugada_e_recusada()
    {
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        var stop = package.StopAt("*pg_dump*");

        ScriptResult? refused = null;
        var daily = await package.RunAsync(Daily, [], Cancellation, async _ =>
        {
            await package.ArrivedAsync(stop, Cancellation);
            refused = await package.RunAsync("atualizar.sh", ["juker:nova"], Cancellation);
            SimulatedPackage.Release(stop);
        });

        refused!.Error.Should().Contain(Busy);
        refused.ExitCode.Should().Be(1);
        // Quem prova a cópia é o Postgres de verdade (BackupProofTests). Aqui, ela só precisa ter sido feita
        daily.Output.Should().Contain("Cópia pronta", "a cópia continua. Tela:\n{0}", daily.Screen);
        package.Image.Should().Be("juker:boa");
    }
}
