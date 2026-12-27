using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A caixa "Aceitar músicas do YouTube" da tela "Agora" (SPEC-0014, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class ExternalSongsTests : AdminTestContext
{
    private const string Accept = "Aceitar músicas do YouTube";

    [Theory]
    [InlineData(true, "true", "0")]
    [InlineData(false, "false", "1")]
    [Trait("Spec", "SPEC-0014:UT-04")]
    public void A_caixa_diz_se_o_bar_aceita_e_um_toque_manda_o_contrario(bool accepts, string isChecked, string sent)
    {
        // Com os pedidos recebidos e com eles pausados, que não mudam a caixa
        foreach (var model in new[] { Bar.Quiet, Bar.Quiet.NotAccepting() })
        {
            var panel = DrawFragment(model with { AcceptsExternalSongs = accepts });

            var box = panel.All("[role='checkbox']").Should().ContainSingle().Subject;
            box.LocalName.Should().Be("button", "a caixa funciona sem JavaScript");
            Panel.TextOf(box).Should().Be(Accept);
            box.GetAttribute("aria-checked").Should().Be(isChecked);
            var (action, fields) = Panel.SendingOf(box);
            action.Should().Be("/admin/youtube");
            fields.Should().Equal(new Dictionary<string, string>(StringComparer.Ordinal) { ["aceitar"] = sent });
            panel.QuestionOf(box).Should().BeNull("a caixa vale no primeiro toque");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:UT-04")]
    public void Sem_chave_ou_com_limite_0_a_caixa_nao_aparece()
    {
        var panel = DrawFragment(Bar.Quiet with { AcceptsExternalSongs = null });

        panel.Buttons.Should().Contain("Pausar pedidos").And.NotContain(Accept);
        panel.All("[role='checkbox']").Should().BeEmpty();
        panel.Text.Should().NotContain("YouTube");
    }
}
