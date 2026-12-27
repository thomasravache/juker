using AwesomeAssertions;
using Juker.Infrastructure.Telemetry;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>A conta das respostas 500 quando o relógio do servidor é acertado para trás.</summary>
[Trait("Category", "Unit")]
public sealed class ServerErrorAlertsTests
{
    [Fact]
    [Trait("Spec", "SPEC-0008:IT-06")]
    public void Erro_de_antes_de_o_relogio_voltar_1_hora_nao_segura_os_outros_na_conta_de_5_min()
    {
        // Dado um erro às 22:00:00 e o relógio que volta para as 21:00:00
        var alerts = new ServerErrorAlerts();
        alerts.Add(BarNight.At("22:00:00"));

        // Quando vem um erro a cada 5 min até as 21:50:00, então nenhum aviso sai: nunca há dois nos mesmos 5 min
        for (var at = BarNight.At("21:00:00"); at <= BarNight.At("21:50:00"); at = at.AddMinutes(5))
        {
            alerts.Add(at);
            alerts.Read(at).Should().BeEmpty("às {0:HH:mm} UTC só há um erro nos últimos 5 min", at);
        }

        // E a conta continua certa: às 21:52:00 o décimo erro ainda não avisa, e o 11º avisa
        AddAt("21:52:00", 9);
        Read("21:52:00").Should().BeEmpty();
        AddAt("21:52:00", 1);
        Read("21:52:00").Should().Equal("O Juker respondeu com erro 11 vezes em 5 min.");

        // E a volta sai 5 min depois do último, contada desde o das 21:50:00
        Read("21:56:59").Should().BeEmpty();
        Read("21:57:00").Should().Equal("O Juker voltou a responder sem erro (7 min).");

        IReadOnlyList<string> Read(string hour) => alerts.Read(BarNight.At(hour));

        void AddAt(string hour, int times)
        {
            for (var turn = 0; turn < times; turn++)
            {
                alerts.Add(BarNight.At(hour));
            }
        }
    }
}
