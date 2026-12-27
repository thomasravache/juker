using System.Globalization;
using AwesomeAssertions;
using Juker.Modules.Catalog.Domain;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class SearchQuotaTests
{
    [Theory]
    [InlineData("2030-01-02T07:59:59Z", "2030-01-01")]
    [InlineData("2030-01-02T08:00:00Z", "2030-01-02")]
    [InlineData("2030-07-02T06:59:59Z", "2030-07-01")]
    [InlineData("2030-07-02T07:00:00Z", "2030-07-02")]
    [InlineData("2030-01-02T04:59:59-03:00", "2030-01-01")]
    [InlineData("2030-01-02T05:00:00-03:00", "2030-01-02")]
    [Trait("Spec", "SPEC-0014:UT-02")]
    public void Dia_de_cota_vira_a_meia_noite_da_California(string instant, string day) =>
        SearchQuota.DayOf(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture))
            .Should().Be(DateOnly.Parse(day, CultureInfo.InvariantCulture));
}
