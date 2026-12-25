using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

[Trait("Category", "Unit")]
public sealed class BadgeTests : BunitContext
{
    [Fact]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void Cada_tipo_mostra_o_texto_com_a_sua_cara_e_Plain_e_o_padrao()
    {
        var badges = Enum.GetValues<BadgeKind>()
            .Select(kind => Render<Badge>(parameters => parameters.Add(badge => badge.Kind, kind).AddChildContent("Karaokê")))
            .ToList();

        badges.Should().HaveCount(4)
            .And.AllSatisfy(badge => badge.Find("*").TextContent.Trim().Should().Be("Karaokê"));
        badges.Select(badge => badge.Markup).Should().OnlyHaveUniqueItems();
        Render<Badge>(parameters => parameters.AddChildContent("Karaokê")).Markup.Should().Be(badges[0].Markup);
    }
}
