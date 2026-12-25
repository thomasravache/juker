using System.Globalization;
using AwesomeAssertions;
using Juker.TestKit.E2E;
using Xunit;

namespace Juker.E2ETests.Harness;

public sealed class NightClockTests
{
    [Theory]
    [InlineData("2030-01-04T19:59:00-03:00", 60)]
    [InlineData("2030-01-04T19:59:59.500-03:00", 1)]
    [InlineData("2030-01-04T20:00:00-03:00", 0)]
    [InlineData("2030-01-04T20:00:01-03:00", 86_399)]
    [InlineData("2030-01-04T05:59:00-03:00", 50_460)]
    [Trait("Category", "Unit")]
    [Trait("Spec", "SPEC-0031:UT-02")]
    public void Segundos_ate_as_proximas_20h_de_Sao_Paulo_sao_arredondados_para_cima(string saoPaulo, int expected)
    {
        // Dado um horário de São Paulo, lido em UTC como o relógio da máquina o entrega
        var now = DateTimeOffset.Parse(saoPaulo, CultureInfo.InvariantCulture).ToUniversalTime();

        // Quando os segundos até as próximas 20:00 são calculados, então dão o esperado
        NightClock.SecondsUntilNight(now).Should().Be(expected);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Spec", "SPEC-0031:IT-05")]
    public async Task As_05h59_o_relogio_do_servidor_e_adiantado_numa_unica_chamada()
    {
        // Dado um servidor local que anota os pedidos e o relógio da máquina às 05:59:00 em São Paulo
        await using var server = await RecordingControlServer.StartAsync(TestContext.Current.CancellationToken);

        // Quando o relógio do servidor é adiantado
        await NightClock.AdvanceToNightAsync(server.Control, new FixedClock(At("2030-01-04T05:59:00-03:00")));

        // Então chega um único pedido, com os segundos que faltam para as 20:00
        server.Requests.Should().Equal("""POST /_test/clock/advance {"seconds":50460}""");
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Spec", "SPEC-0031:IT-05")]
    public async Task As_20h_em_ponto_o_servidor_nao_recebe_chamada()
    {
        // Dado um servidor local que anota os pedidos e o relógio da máquina às 20:00:00 em São Paulo
        await using var server = await RecordingControlServer.StartAsync(TestContext.Current.CancellationToken);

        // Quando o relógio do servidor seria adiantado
        await NightClock.AdvanceToNightAsync(server.Control, new FixedClock(At("2030-01-04T20:00:00-03:00")));

        // Então nenhum pedido chega
        server.Requests.Should().BeEmpty();
    }

    private static DateTimeOffset At(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
