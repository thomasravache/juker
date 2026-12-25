using System.Net;
using AwesomeAssertions;
using Juker.SharedKernel;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Security;

[Trait("Category", "Unit")]
public sealed class NetworkKeyTests
{
    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:a:b:c:d", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:3::1", "2001:db8:1:3::/64")]
    [InlineData(null, "unknown")]
    [Trait("Spec", "SPEC-0009:UT-02")]
    public void Quem_esta_na_mesma_rede_tem_a_mesma_chave(string? address, string key) =>
        NetworkKey.Of(address is null ? null : IPAddress.Parse(address)).Should().Be(key);
}
