using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

[Trait("Category", "Unit")]
public sealed class FieldTests : BunitContext
{
    private const string Required = "Preencha o nome.";

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Com_erro_o_campo_fica_invalido_e_ligado_ao_texto()
    {
        var field = Render<Field>(parameters => parameters
            .Add(field => field.Name, "nome")
            .Add(field => field.Label, "Nome")
            .Add(field => field.Error, Required));

        // Então o rótulo aponta para o campo, que manda o nome certo no formulário
        var input = field.Find("input");
        input.Id.Should().Be("nome");
        input.GetAttribute("name").Should().Be("nome");
        field.Find("label[for='nome']").TextContent.Trim().Should().Be("Nome");

        // E o campo está marcado e ligado ao texto do erro
        input.GetAttribute("aria-invalid").Should().Be("true");
        var described = (input.GetAttribute("aria-describedby") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        described.Select(id => field.Find($"[id='{id}']").TextContent.Trim()).Should().Contain(Required);
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Sem_erro_o_campo_nao_fica_marcado()
    {
        var field = Render<Field>(parameters => parameters
            .Add(field => field.Name, "nome")
            .Add(field => field.Label, "Nome"));

        var input = field.Find("input");
        field.Find("label[for='nome']").TextContent.Trim().Should().Be("Nome");
        input.Id.Should().Be("nome");
        input.HasAttribute("aria-invalid").Should().BeFalse();
        input.HasAttribute("aria-describedby").Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-01")]
    public void Valor_dica_e_os_outros_atributos_chegam_ao_campo()
    {
        var field = Render<Field>(parameters => parameters
            .Add(field => field.Name, "comanda")
            .Add(field => field.Label, "Comanda")
            .Add(field => field.Value, "12")
            .Add(field => field.Hint, "O número do cartão.")
            .AddUnmatched("id", "numero")
            .AddUnmatched("type", "text")
            .AddUnmatched("inputmode", "numeric")
            .AddUnmatched("autocomplete", "off")
            .AddUnmatched("maxlength", "4"));

        // Então o id da página vale, e o rótulo o acompanha
        var input = field.Find("input");
        input.Id.Should().Be("numero");
        field.Find("label[for='numero']").TextContent.Trim().Should().Be("Comanda");

        // E o resto chega como foi escrito
        input.GetAttribute("name").Should().Be("comanda");
        input.GetAttribute("value").Should().Be("12");
        input.GetAttribute("type").Should().Be("text");
        input.GetAttribute("inputmode").Should().Be("numeric");
        input.GetAttribute("autocomplete").Should().Be("off");
        input.GetAttribute("maxlength").Should().Be("4");
        field.Markup.Should().Contain("O número do cartão.");
    }
}
