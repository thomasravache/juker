using AngleSharp.Dom;
using AwesomeAssertions;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A pergunta de "Bloquear comanda", que conta aparelhos sem dizer quais.</summary>
[Trait("Category", "Unit")]
public sealed class BlockQuestionTests : AdminTestContext
{
    private const string Question = "Bloquear a comanda 12 até o fim da noite? As músicas dela saem da fila.";
    private const string OneDevice = "Pediu por ela 1 aparelho.";
    private const string TwoDevices = "Pediram por ela 2 aparelhos.";

    private static readonly Guid One = Guid.Parse("0d1f6a52-7c1b-4e0e-9a55-3b7e6c2f9a10");
    private static readonly Guid Other = Guid.Parse("c4b8e2d7-15f3-4a6c-8d29-60a1f7be4d33");

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-04")]
    public void Um_aparelho_com_dois_pedidos_conta_uma_vez()
    {
        var model = Bar.Quiet.Playing(Bar.House("Anna Júlia"))
            .Waiting(Bar.Request(12, "Evidências", device: One), Bar.Request(7, "Boate Azul"), Bar.Request(12, "Fio de Cabelo", device: One));

        ShouldAsk(model, $"{Question} {OneDevice}", buttons: 2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-04")]
    public void O_aparelho_da_musica_que_toca_tambem_conta()
    {
        var model = Bar.Quiet.Playing(Bar.Request(12, "Tempo Perdido", device: One))
            .Waiting(Bar.Request(7, "Boate Azul"), Bar.Request(12, "Evidências", device: Other), Bar.Request(12, "Fio de Cabelo", device: Other));

        ShouldAsk(model, $"{Question} {TwoDevices}", buttons: 3);
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-04")]
    public void O_formulario_so_aceita_de_1_a_5_numeros_e_a_pergunta_dele_nao_fala_de_aparelhos()
    {
        var page = DrawPage(Bar.Quiet.Waiting(Bar.Request(12, "Evidências", device: One)));

        var button = page.Button("Bloquear");
        Panel.SendingOf(button).Action.Should().Be("/admin/bloquear");
        var field = button.Closest("form")!.QuerySelector("input[name='comanda']");
        field.Should().NotBeNull();
        field.HasAttribute("required").Should().BeTrue();
        field.GetAttribute("pattern").Should().Be("[0-9]{1,5}");
        page.All($"label[for='{field.Id}']").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Bloquear comanda nº");

        var question = page.QuestionOf(button);
        question.Should().NotBeNull();
        Panel.QuestionText(question).Should().StartWith("Bloquear a comanda").And.EndWith("As músicas dela saem da fila.");
        ButtonsOf(question).Should().Equal("Bloquear", "Cancelar");
        question.Closest("[data-live]").Should().BeNull("a troca do trecho apagaria o número que o script escreveu");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-04")]
    public void Nenhum_codigo_de_aparelho_aparece_no_HTML()
    {
        var model = Bar.Quiet.Playing(Bar.Request(12, "Evidências", device: One)).Waiting(Bar.Request(12, "Boate Azul", device: Other));

        var html = DrawPage(model).Html;

        html.Should().Contain($"{model.Queue.Next[0].RequestId}", "a tela mostra os pedidos");
        foreach (var device in new[] { One, Other })
        {
            html.Should().NotContainEquivalentOf($"{device:D}").And.NotContainEquivalentOf($"{device:N}");
        }
    }

    // Em cada música da comanda há um botão igual, e todos perguntam o mesmo.
    private void ShouldAsk(NowModel model, string text, int buttons)
    {
        var panel = DrawFragment(model);
        var blocking = panel.All("button")
            .Where(button => button.Closest("dialog") is null && string.Equals(Panel.TextOf(button), "Bloquear comanda 12", StringComparison.Ordinal)).ToList();
        blocking.Should().HaveCount(buttons);
        foreach (var button in blocking)
        {
            var question = panel.QuestionOf(button);
            question.Should().NotBeNull();
            Panel.QuestionText(question).Should().Be(text);
            ButtonsOf(question).Should().Equal("Bloquear comanda 12", "Cancelar");
        }
    }

    private static IEnumerable<string> ButtonsOf(IElement question) =>
        question.QuerySelectorAll("form[method='dialog'] button").Select(Panel.TextOf);
}
