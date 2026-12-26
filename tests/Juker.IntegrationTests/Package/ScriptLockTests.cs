using System.Runtime.Versioning;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>Atualizar, copiar e restaurar não rodam ao mesmo tempo na mesma pasta.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class ScriptLockTests
{
    private const string Busy = "Outro comando do Juker está rodando nesta pasta. Espere ele terminar e tente de novo.";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    // O atualizar.sh e o restaurar.sh param dentro da cópia que eles mesmos chamam, ou logo depois dela.
    [Theory]
    [InlineData("copia.sh", "*pg_dump*", "copia.sh")]
    [InlineData("atualizar.sh", "*pg_dump*", "copia.sh")]
    [InlineData("copia.sh", "*pg_dump*", "restaurar.sh")]
    [InlineData("restaurar.sh", "*|compose stop juker", "atualizar.sh")]
    [Trait("Spec", "SPEC-0035:IT-12")]
    public async Task Segundo_comando_na_mesma_pasta_sai_sem_mudar_nada(string first, string stopAt, string second)
    {
        // Dado um comando parado no meio
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        var stop = package.StopAt(stopAt);
        ScriptResult? refused = null;
        var before = "";
        var after = "";

        // Quando outro começa
        var result = await package.RunAsync(first, Arguments(package, first), Cancellation, async _ =>
        {
            await package.ArrivedAsync(stop, Cancellation);
            before = State(package);
            refused = await package.RunAsync(second, Arguments(package, second), Cancellation);
            after = State(package);
            SimulatedPackage.Release(stop);
        });

        // Então o segundo sai na hora, e o primeiro termina o que fazia, com a cópia dele
        refused!.Error.Should().Contain(Busy, "o {0} está no meio. Tela do {1}:\n{2}", first, second, refused.Output);
        refused.ExitCode.Should().Be(1);
        after.Should().Be(before, "o segundo não muda nada");
        result.ExitCode.Should().Be(0, "o {0} continua. Tela:\n{1}", first, result.Screen);
        result.Output.Should().Contain("Cópia pronta: copias/juker-");
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-12")]
    public async Task Comando_que_morreu_ou_deixou_um_processo_para_tras_nao_prende_o_seguinte()
    {
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        var stop = package.StopAt("*pg_dump*");

        // Dado uma cópia que recusa outra e morre sem poder limpar nada
        ScriptResult? refused = null;
        await package.RunAsync("copia.sh", [], Cancellation, async script =>
        {
            await package.ArrivedAsync(stop, Cancellation);
            refused = await package.RunAsync("copia.sh", [], Cancellation);
            await ChildProcess.SignalGroupAsync("KILL", script, Cancellation);
        });
        refused!.Error.Should().Contain(Busy, "a primeira ainda estava rodando");

        // E uma atualização que terminou, mas deixou rodando um servidor de compilação do .NET
        package.LeaveBuildServer();
        var update = await package.RunAsync("atualizar.sh", [], Cancellation, environment: package.BuildEnvironment());
        update.ExitCode.Should().Be(0, "a cópia morta não prende a atualização. Tela:\n{0}", update.Screen);

        // Quando outro comando começa, então ele roda
        var next = await package.RunAsync("copia.sh", [], Cancellation);
        next.ExitCode.Should().Be(0, "o processo que ficou não é um comando do Juker. Tela:\n{0}", next.Screen);
    }

    [Fact]
    [Trait("Spec", "SPEC-0035:IT-12")]
    public async Task Pergunta_da_restauracao_nao_prende_a_pasta_e_a_trava_volta_depois_da_resposta()
    {
        // Dado uma restauração parada na pergunta
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        var restoring = package.RunAsync("restaurar.sh", Arguments(package, "restaurar.sh"), Cancellation, answerWaits: true);
        try
        {
            await package.CheckedAsync(Cancellation);

            // Então o copia.sh roda. A pergunta vem logo depois da conferência: até lá, ele ainda pode ser recusado
            ScriptResult? allowed = null;
            await SimulatedPackage.WaitUntilAsync(
                async () => (allowed = await package.RunAsync("copia.sh", [], Cancellation)).ExitCode == 0, Cancellation);
            allowed!.ExitCode.Should().Be(0, "enquanto a pessoa não responde, o copia.sh roda. Tela:\n{0}", allowed.Screen);

            // Quando ela responde com outro comando no meio
            var copying = package.StopAt("*pg_dump*");
            var before = "";
            var after = "";
            var copy = await package.RunAsync("copia.sh", [], Cancellation, async _ =>
            {
                await package.ArrivedAsync(copying, Cancellation);
                before = State(package);
                package.Answer();
                await restoring;
                after = State(package);
                SimulatedPackage.Release(copying);
            });

            // Então a restauração é recusada sem mudar nada, e o outro termina
            var refused = await restoring;
            refused.Error.TrimEnd().Should().EndWith(Busy, "o copia.sh está no meio, e é só isso que a pessoa precisa saber");
            refused.ExitCode.Should().Be(1);
            after.Should().Be(before, "a restauração recusada não muda nada");
            copy.ExitCode.Should().Be(0, "a cópia continua. Tela:\n{0}", copy.Screen);
        }
        finally
        {
            package.Answer();
            await restoring;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0035:IT-09")]
    public async Task Copia_que_some_ou_e_cortada_durante_a_pergunta_e_recusada_com_o_Juker_no_ar(bool disappears)
    {
        // Dado uma restauração parada na pergunta, com a cópia já conferida
        using var package = new SimulatedPackage();
        await package.PutOnAirAsync("juker:boa", Cancellation);
        var arguments = Arguments(package, "restaurar.sh");
        var result = await package.RunAsync(
            "restaurar.sh",
            arguments,
            Cancellation,
            async _ =>
            {
                await package.CheckedAsync(Cancellation);

                // Quando o arquivo some ou é cortado antes da resposta: com a pasta livre, outro comando pode mexer nele
                if (disappears)
                {
                    File.Delete(arguments[0]);
                }
                else
                {
                    await File.WriteAllTextAsync(arguments[0], "da", Cancellation);
                }

                package.Answer();
            },
            answerWaits: true);

        // Então ela é recusada antes da cópia de agora e de parar o Juker
        result.Error.TrimEnd().Should().EndWith("Esse arquivo não é uma cópia inteira do Juker.");
        result.ExitCode.Should().Be(1);
        package.Calls.Should().NotContain(call => call.Contains("pg_dump", StringComparison.Ordinal), "nada é copiado")
            .And.NotContain(call => call.EndsWith("|compose stop juker", StringComparison.Ordinal), "o Juker não para");
        package.State.Should().Equal("no-ar");
    }

    private static string[] Arguments(SimulatedPackage package, string script)
    {
        var backup = Path.Combine(package.Folder.Elsewhere, "copia.dump");
        File.WriteAllText(backup, "dados");
        return script switch
        {
            "atualizar.sh" => ["juker:nova"],
            "restaurar.sh" => [backup],
            _ => [],
        };
    }

    // O .env, as cópias, uma por uma, e o que foi pedido ao Compose.
    private static string State(SimulatedPackage package) => string.Join('\n',
    [
        File.ReadAllText(package.Folder.EnvFile),
        .. Directory.GetFiles(package.Folder.Backups).Order(StringComparer.Ordinal).Select(file => $"{file}: {File.ReadAllText(file)}"),
        .. package.Calls.Where(call => call.Contains("|compose ", StringComparison.Ordinal)),
    ]);
}
