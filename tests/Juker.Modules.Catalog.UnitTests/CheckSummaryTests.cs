using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class CheckSummaryTests
{
    [Theory]
    [InlineData(312, 5, 1, 4, "Conferidas 312: 5 saíram, 1 voltou, 4 mudaram.")]
    [InlineData(1, 1, 0, 0, "Conferida 1: 1 saiu, 0 voltaram, 0 mudaram.")]
    [InlineData(0, 0, 0, 0, "Conferidas 0: 0 saíram, 0 voltaram, 0 mudaram.")]
    [InlineData(10_000, 0, 2, 1, "Conferidas 10000: 0 saíram, 2 voltaram, 1 mudou.")]
    [Trait("Spec", "SPEC-0038:UT-03")]
    public void So_o_numero_1_pede_singular(int songs, int left, int returned, int changed, string text) =>
        CheckSummary.Text(new CheckCount(songs, left, returned, changed)).Should().Be(text);
}
