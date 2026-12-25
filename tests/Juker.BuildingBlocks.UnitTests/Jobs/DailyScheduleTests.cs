using System.Globalization;
using AwesomeAssertions;
using Juker.Infrastructure.Jobs;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Jobs;

[Trait("Category", "Unit")]
public sealed class DailyScheduleTests
{
    [Theory]
    [InlineData("2030-01-01T07:00:00Z", "2030-01-01T08:15:00Z")]
    [InlineData("2030-01-01T08:14:59Z", "2030-01-01T08:15:00Z")]
    [InlineData("2030-01-01T08:15:00Z", "2030-01-02T08:15:00Z")]
    [InlineData("2030-01-02T02:00:00Z", "2030-01-02T08:15:00Z")]
    [InlineData("2030-12-31T12:00:00Z", "2031-01-01T08:15:00Z")]
    [Trait("Spec", "SPEC-0034:UT-01")]
    public void Proximo_horario_e_o_05h15_seguinte_de_Sao_Paulo(string now, string expected)
    {
        DailySchedule.Next(At(now)).Should().Be(At(expected));
    }

    private static DateTimeOffset At(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
}
