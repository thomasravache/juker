using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

[Trait("Category", "Unit")]
public sealed class NoticeTests : BunitContext
{
    [Theory]
    [InlineData(NoticeKind.Info, "status")]
    [InlineData(NoticeKind.Warning, "status")]
    [InlineData(NoticeKind.Error, "alert")]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void So_o_erro_interrompe_o_leitor_de_tela(NoticeKind kind, string role)
    {
        var notice = Render<Notice>(parameters => parameters.Add(notice => notice.Kind, kind).AddChildContent("Pedidos pausados."));

        // Então há um papel só, o do tipo, com o texto e o ícone dentro
        var strip = notice.FindAll("[role='status'], [role='alert']").Should().ContainSingle().Subject;
        strip.GetAttribute("role").Should().Be(role);
        strip.TextContent.Trim().Should().Be("Pedidos pausados.");
        strip.QuerySelector("svg[aria-hidden='true']").Should().NotBeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void Info_e_o_padrao() =>
        Render<Notice>(parameters => parameters.AddChildContent("Pronto.")).Markup.Should().NotBeEmpty()
            .And.Be(Render<Notice>(parameters => parameters.Add(notice => notice.Kind, NoticeKind.Info).AddChildContent("Pronto.")).Markup);
}
