using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

/// <summary>A classe da página soma à do botão. Trocar tiraria a cor e os 44×44 px, que vêm da classe do componente.</summary>
[Trait("Category", "Unit")]
public sealed class ButtonClassTests : BunitContext
{
    [Theory]
    [InlineData(null)]
    [InlineData("/x")]
    [Trait("Spec", "SPEC-0048:UT-01")]
    public void Classe_passada_ao_botao_soma_a_do_componente(string? href)
    {
        foreach (var kind in Enum.GetValues<ButtonKind>())
        {
            var own = ClassesOf(kind, href, classes: null);
            own.Should().NotBeEmpty();

            ClassesOf(kind, href, "largo do-rodape").Should().BeEquivalentTo([.. own, "largo", "do-rodape"], "o tipo é {0}", kind);
        }
    }

    private List<string> ClassesOf(ButtonKind kind, string? href, string? classes) =>
        [.. Render<Button>(parameters =>
        {
            parameters.Add(button => button.Kind, kind).Add(button => button.Href, href).AddChildContent("Pular");
            if (classes is not null)
            {
                parameters.AddUnmatched("class", classes);
            }
        }).Find("a, button").ClassList];
}
