using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

[Trait("Category", "Unit")]
public sealed class ButtonTests : BunitContext
{
    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Sem_nada_a_mais_e_um_botao_de_envio()
    {
        var button = Render<Button>(parameters => parameters.AddChildContent("Enviar")).Find("button");

        button.GetAttribute("type").Should().Be("submit");
        button.TextContent.Trim().Should().Be("Enviar");
        button.HasAttribute("data-once").Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Com_Once_leva_a_marca_do_toque_unico()
    {
        var button = Render<Button>(parameters => parameters.Add(button => button.Once, true).AddChildContent("Pedir"));

        button.Find("button[type='submit']").HasAttribute("data-once").Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Com_Href_e_um_link()
    {
        var button = Render<Button>(parameters => parameters.Add(button => button.Href, "/x").AddChildContent("Ver a fila"));

        var link = button.Find("a");
        link.GetAttribute("href").Should().Be("/x");
        link.TextContent.Trim().Should().Be("Ver a fila");
        button.FindAll("button").Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Os_outros_atributos_chegam_ao_botao()
    {
        var button = Render<Button>(parameters => parameters
            .AddUnmatched("id", "pular")
            .AddUnmatched("name", "acao")
            .AddUnmatched("value", "pular")
            .AddUnmatched("type", "button")
            .AddChildContent("Pular")).Find("button");

        button.Id.Should().Be("pular");
        button.GetAttribute("name").Should().Be("acao");
        button.GetAttribute("value").Should().Be("pular");
        button.GetAttribute("type").Should().Be("button");
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Primary_e_o_padrao_e_cada_tipo_tem_a_sua_cara()
    {
        var kinds = Enum.GetValues<ButtonKind>().Select(MarkupOf).ToList();

        kinds.Should().HaveCount(3).And.OnlyHaveUniqueItems();
        Render<Button>(parameters => parameters.AddChildContent("Enviar")).Markup.Should().Be(MarkupOf(ButtonKind.Primary));
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Com_Icon_o_desenho_vem_junto_do_texto()
    {
        var button = Render<Button>(parameters => parameters.Add(button => button.Icon, "search").AddChildContent("Buscar")).Find("button");

        button.QuerySelector("svg[aria-hidden='true']").Should().NotBeNull();
        button.TextContent.Trim().Should().Be("Buscar");
    }

    private string MarkupOf(ButtonKind kind) =>
        Render<Button>(parameters => parameters.Add(button => button.Kind, kind).AddChildContent("Enviar")).Markup;
}
