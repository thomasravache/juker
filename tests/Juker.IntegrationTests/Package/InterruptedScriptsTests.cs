using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>Os scripts do pacote interrompidos: Ctrl+C, terminal fechado, queda de energia e o que sobra na pasta.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class InterruptedScriptsTests
{
    private const string BackToGood = "A atualização foi interrompida. O Juker voltou para juker:boa.";

    private static readonly Dictionary<string, string> ShortWait = new(StringComparer.Ordinal) { ["JUKER_WAIT_SECONDS"] = "1" };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("INT")]
    [InlineData("TERM")]
    [InlineData("HUP")]
    [Trait("Spec", "SPEC-0035:IT-11")]
    public async Task Atualizacao_interrompida_na_espera_volta_para_a_versao_anterior(string signal)
    {
        // Dado uma versão boa no ar
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);

        // Quando o script é interrompido esperando por uma que não fica pronta
        var result = await package.RunAsync("atualizar.sh", ["juker:ruim"], Cancellation, async script =>
        {
            await package.WaitingAsync(Cancellation);
            await package.SignalAsync(signal, script, Cancellation);
        });

        // Então a boa volta ao .env e ao ar, e a tela diz isso
        ShouldBeBackToGood(package);
        result.Screen.Should().Contain(BackToGood);
        result.ExitCode.Should().NotBe(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-11")]
    public async Task Terminal_fechado_na_espera_nao_impede_a_volta()
    {
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);

        // Quando a conexão cai: a tela some e só depois chega o sinal
        var result = await package.RunAsync(
            "atualizar.sh",
            ["juker:ruim"],
            Cancellation,
            async script =>
            {
                await package.WaitingAsync(Cancellation);
                await package.CloseScreenAsync(Cancellation);
                await package.SignalAsync("HUP", script, Cancellation);
            },
            screenCloses: true);

        ShouldBeBackToGood(package);
        result.ExitCode.Should().NotBe(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-11")]
    public async Task Segundo_sinal_durante_a_volta_nao_a_impede()
    {
        // Dado uma atualização que para ao subir a imagem ruim e, de novo, ao subir a boa de volta
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        var goingUp = package.StopAt("juker:ruim|compose up -d");
        var goingBack = package.StopAt("juker:boa|compose up -d");

        // Quando chega um Ctrl+C em cada parada
        var result = await package.RunAsync("atualizar.sh", ["juker:ruim"], Cancellation, async script =>
        {
            await package.ArrivedAsync(goingUp, Cancellation);
            await package.SignalAsync("INT", script, Cancellation);
            await package.ArrivedAsync(goingBack, Cancellation);
            await package.SignalAsync("INT", script, Cancellation);
            SimulatedPackage.Release(goingBack);
        });

        ShouldBeBackToGood(package);
        result.Screen.Should().Contain(BackToGood);
        result.ExitCode.Should().NotBe(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-11")]
    public async Task Primeira_instalacao_interrompida_fica_com_a_imagem_nova_e_pede_para_rodar_de_novo()
    {
        using var package = new SimulatedPackage();

        var result = await package.RunAsync("atualizar.sh", ["juker:ruim"], Cancellation, async script =>
        {
            await package.WaitingAsync(Cancellation);
            await package.SignalAsync("INT", script, Cancellation);
        });

        package.Image.Should().Be("juker:ruim");
        result.Screen.Should().Contain("A atualização foi interrompida e não há versão anterior. Rode ./atualizar.sh de novo.");
        result.ExitCode.Should().NotBe(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-11")]
    public async Task Depois_de_uma_queda_de_energia_na_espera_a_anterior_e_a_ultima_que_ficou_pronta()
    {
        // Dado uma atualização morta na espera, sem chance de desfazer nada
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        await package.RunAsync("atualizar.sh", ["juker:ruim-1"], Cancellation, async script =>
        {
            await package.WaitingAsync(Cancellation);
            await package.SignalAsync("KILL", script, Cancellation);
        });

        // Quando a atualização seguinte também recebe uma imagem ruim
        var result = await package.RunAsync("atualizar.sh", ["juker:ruim-2"], Cancellation, environment: ShortWait);

        // Então quem volta é a boa, e não a que nunca ficou pronta
        result.Error.Should().Contain("O Juker voltou para juker:boa.");
        ShouldBeBackToGood(package);
        result.ExitCode.Should().Be(1);
    }

    [Theory]
    [InlineData("INT")]
    [InlineData("TERM")]
    [InlineData("HUP")]
    [Trait("Spec", "SPEC-0035:IT-11")]
    public async Task Atualizacao_interrompida_na_montagem_nao_deixa_a_pasta_temporaria(string signal)
    {
        // Dado uma montagem parada no meio, com arquivos na pasta temporária
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        var environment = package.BuildEnvironment();
        var publishing = package.StopAtPublish();
        var halfway = Array.Empty<string>();

        var result = await package.RunAsync(
            "atualizar.sh",
            [],
            Cancellation,
            async script =>
            {
                await package.ArrivedAsync(publishing, Cancellation);
                halfway = Directory.GetFileSystemEntries(environment["TMPDIR"]);
                await package.SignalAsync(signal, script, Cancellation);
            },
            environment);

        // Então ela some, e a versão no ar continua a mesma
        halfway.Should().ContainSingle("a montagem precisa estar no meio. Tela:\n{0}", result.Screen);
        Directory.GetFileSystemEntries(environment["TMPDIR"]).Should().BeEmpty("a montagem foi interrompida");
        package.Image.Should().Be("juker:boa");
        result.ExitCode.Should().NotBe(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-06")]
    public async Task Copia_seguinte_apaga_as_incompletas_que_sobraram()
    {
        // Dado o que uma queda de energia deixou no meio de duas cópias, e uma cópia inteira
        using var package = new SimulatedPackage();
        Directory.CreateDirectory(package.Folder.Backups);
        foreach (var name in (string[])[".incompleta-aB3dE9", ".incompleta-Zz0Zz0", "juker-2026-01-01-0400.dump", "lista.txt"])
        {
            await File.WriteAllTextAsync(Path.Combine(package.Folder.Backups, name), "dados", Cancellation);
        }

        var result = await package.RunAsync("copia.sh", [], Cancellation);

        // Então só as incompletas somem
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        var names = Directory.GetFiles(package.Folder.Backups).Select(Path.GetFileName).ToList();
        names.Should().NotContain(name => name!.StartsWith(".incompleta-", StringComparison.Ordinal));
        names.Should().HaveCount(3).And.Contain(["juker-2026-01-01-0400.dump", "lista.txt"]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-09")]
    public async Task Restauracao_que_falha_e_nao_consegue_religar_o_Juker_diz_que_ele_ficou_parado()
    {
        const string Failed = "A restauração falhou. Os dados de antes continuam valendo.";
        const string Stopped = "O Juker ficou parado. Rode: docker compose up -d";
        using var package = new SimulatedPackage();
        var backup = Path.Combine(package.Folder.Elsewhere, "copia.dump");
        await File.WriteAllTextAsync(backup, "dados", Cancellation);

        // Dado uma cópia que não entra no banco novo: com o Juker religado, só o aviso da falha
        package.FailWhen("*|*pg_restore --exit-on-error*");
        var restarted = await package.RunAsync("restaurar.sh", [backup], Cancellation);
        restarted.ExitCode.Should().Be(1);
        restarted.Error.Should().Contain(Failed).And.NotContain(Stopped);

        // Quando nem o Juker volta a ligar, então sai mais uma linha, com o que fazer
        package.FailWhen("*|*pg_restore --exit-on-error*", "*|compose up -d");
        var stopped = await package.RunAsync("restaurar.sh", [backup], Cancellation);
        stopped.ExitCode.Should().Be(1);
        stopped.Error.Split('\n').Should().ContainInOrder(Failed, Stopped);
    }

    private static void ShouldBeBackToGood(SimulatedPackage package)
    {
        package.Image.Should().Be("juker:boa", "a última que ficou pronta volta ao .env");
        package.Completed.Where(call => call.EndsWith("|compose up -d", StringComparison.Ordinal))
            .Should().NotBeEmpty().And.Subject.Last().Should().Be("juker:boa|compose up -d", "a anterior volta ao ar");
    }
}
