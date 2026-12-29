using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

[Trait("Category", "Unit")]
public sealed class IconTests : BunitContext
{
    // A lista fechada da SPEC-0007 (seção 6), com o polegar da SPEC-0049.
    private static readonly string[] Names =
    [
        "search", "list-music", "music", "mic", "play", "pause", "skip-forward", "trash-2", "ban", "tv", "wifi-off", "volume-x",
        "log-out", "qr-code", "undo-2", "rotate-ccw", "check", "x", "info", "triangle-alert", "circle-alert", "lock", "thumbs-up",
    ];

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void Com_Label_o_leitor_de_tela_le_o_nome()
    {
        var svg = Render<Icon>(parameters => parameters.Add(icon => icon.Name, "mic").Add(icon => icon.Label, "Karaokê")).Find("svg");

        svg.GetAttribute("role").Should().Be("img");
        svg.GetAttribute("aria-label").Should().Be("Karaokê");
        svg.HasAttribute("aria-hidden").Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void Sem_Label_fica_escondido_do_leitor_de_tela()
    {
        var svg = Render<Icon>(parameters => parameters.Add(icon => icon.Name, "mic")).Find("svg");

        svg.GetAttribute("aria-hidden").Should().Be("true");
        svg.HasAttribute("role").Should().BeFalse();
        svg.HasAttribute("aria-label").Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void Cada_nome_da_lista_tem_o_seu_desenho()
    {
        var drawings = Names
            .Select(name => Render<Icon>(parameters => parameters.Add(icon => icon.Name, name)).Find("svg").InnerHtml.Trim())
            .ToList();

        drawings.Should().OnlyHaveUniqueItems().And.NotContain(string.Empty);
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-02")]
    public void Nome_fora_da_lista_da_erro_ao_desenhar()
    {
        var render = () => Render<Icon>(parameters => parameters.Add(icon => icon.Name, "foguete"));

        render.Should().Throw<Exception>();
    }
}
