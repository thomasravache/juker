using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

[Trait("Category", "Unit")]
public sealed class DialogTests : BunitContext
{
    [Fact]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void Nasce_fechado_com_a_pergunta_o_conteudo_e_os_dois_botoes()
    {
        var dialog = RenderDialog(danger: false);

        var element = dialog.Find("dialog");
        element.Id.Should().Be("tirar");
        element.HasAttribute("open").Should().BeFalse();
        element.TextContent.Should().Contain("Tirar “Evidências” da lista?").And.Contain("Ela sai na hora.");
        element.QuerySelectorAll("button").Select(button => button.TextContent.Trim()).Should().BeEquivalentTo("Tirar", "Cancelar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void Danger_muda_a_cara_do_botao_que_confirma_e_so_a_dele()
    {
        var common = RenderDialog(danger: false);
        var danger = RenderDialog(danger: true);

        ButtonOf(danger, "Tirar").Should().NotBe(ButtonOf(common, "Tirar"));
        ButtonOf(danger, "Cancelar").Should().Be(ButtonOf(common, "Cancelar"));
    }

    private IRenderedComponent<Dialog> RenderDialog(bool danger) => Render<Dialog>(parameters => parameters
        .Add(dialog => dialog.Id, "tirar")
        .Add(dialog => dialog.Title, "Tirar “Evidências” da lista?")
        .Add(dialog => dialog.Confirm, "Tirar")
        .Add(dialog => dialog.Danger, danger)
        .AddChildContent("Ela sai na hora."));

    private static string ButtonOf(IRenderedComponent<Dialog> dialog, string text) =>
        dialog.FindAll("button").Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal)).OuterHtml;
}
