using System.Globalization;
using AwesomeAssertions;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>A noite em que o resumo abre e a mais antiga que ele mostra (SPEC-0039, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class SummaryNightsTests
{
    [Theory]
    [InlineData("06:00", "05:59", 1, 1)]
    [InlineData("06:00", "06:00", 1, 2)]
    [InlineData("06:00", "11:59", 1, 2)]
    [InlineData("06:00", "12:00", 2, 2)]
    [InlineData("06:00", "23:00", 2, 2)]
    [InlineData("00:00", "00:00", 1, 2)]
    [InlineData("00:00", "12:00", 2, 2)]
    [Trait("Spec", "SPEC-0039:UT-03")]
    public void De_manha_abre_na_que_acabou_e_a_primeira_fica_29_dias_antes_da_atual(string cutoff, string hour, int opening, int current)
    {
        var rules = new VenueRules { ComandaMin = 1, ComandaMax = 300, NightCutoff = TimeOnly.Parse(cutoff, CultureInfo.InvariantCulture) };

        // Em UTC, como o relógio do servidor
        var now = new DateTimeOffset(new DateOnly(2030, 1, 2), TimeOnly.Parse(hour, CultureInfo.InvariantCulture), TimeSpan.FromHours(-3))
            .ToUniversalTime();

        SummaryNights.OpeningNight(rules, now).Should().Be(new DateOnly(2030, 1, opening));
        SummaryNights.FirstNight(rules, now).Should().Be(new DateOnly(2029, 12, current + 2));
    }
}
