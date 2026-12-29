using System.Globalization;
using AngleSharp.Dom;
using AwesomeAssertions;
using Bunit;
using Juker.Modules.Venues.Contracts;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A página "Antes de começar" (SPEC-0047, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0047:UT-01")]
public sealed class TermsPageTests : AdminTestContext
{
    private const string Accept = "Aceitar e abrir o painel";
    private const string Box = "Li e aceito em nome do bar.";
    private const string SaoPaulo = "America/Sao_Paulo";

    // O texto da versão 1, palavra por palavra. Mudou aqui, a versão tem de subir.
    private const string Intro =
        "O Juker organiza a fila. Quem toca os vídeos é o YouTube, na conta do bar. Para abrir o painel, alguém da equipe precisa "
        + "concordar com isto em nome do bar:";

    private static readonly (string Topic, string Text)[] Items =
    [
        ("Direitos autorais.", "Tocar música em público no Brasil depende de autorização do ECAD. Quem contrata e paga é o bar."),
        ("Conta do YouTube.", "A TV usa uma conta do YouTube Premium que é do bar. O Juker não pede nem guarda a senha dela."),
        (
            "Regras do YouTube.",
            "Os Termos do YouTube são para uso pessoal, e tocar num bar fica fora deles. O YouTube pode limitar ou cortar a conta, e o "
            + "bar aceita esse risco."),
        ("Cobrança.", "O bar não cobra do cliente para ver, pedir ou passar música na frente."),
        ("Falhas.", "Um vídeo pode sair do ar ou não tocar. O Juker não promete que toda música toca."),
        ("Este aceite.", "Guardamos o nome de quem aceitou, a data e a hora."),
    ];

    private static readonly VenueTerms NotAccepted = new(1, AcceptedBy: null, AcceptedAt: null);
    private static readonly VenueTerms ByAna = new(1, "Ana", new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Sem_aceite_a_pagina_tem_o_texto_inteiro_o_link_a_caixa_e_os_botoes()
    {
        var page = Draw(new TermsModel(NotAccepted, SaoPaulo));

        ShouldHaveTheText(page);
        page.Text.Should().NotContain("Aceito por");
        page.All("[role=alert]").Should().BeEmpty();

        // A caixa vem desmarcada, com o rótulo ligado a ela, e vai com a versão no formulário do botão
        var box = page.All("input[type=checkbox]").Should().ContainSingle().Subject;
        LabelOf(page, box).Should().Be(Box);
        (box.GetAttribute("name"), box.GetAttribute("value")).Should().Be(("aceito", "1"));
        box.HasAttribute("checked").Should().BeFalse("quem marca é a pessoa");
        box.HasAttribute("required").Should().BeFalse("quem recusa é o servidor, com o texto dele");
        var (action, fields) = Panel.SendingOf(page.Button(Accept));
        action.Should().Be("/admin/termos");
        fields.Should().Contain("versao", "1").And.ContainKey("aceito");

        // E dá para sair sem aceitar
        Panel.SendingOf(page.Button("Sair")).Action.Should().Be("/admin/sair");
        page.All("button").Select(Panel.TextOf).Should().Equal(Accept, "Sair");
    }

    [Theory]
    [InlineData("Marque a caixa para continuar.")]
    [InlineData("O texto mudou. Leia de novo antes de aceitar.")]
    public void Recusado_a_pagina_diz_o_motivo_e_traz_tudo_de_novo(string error)
    {
        var page = Draw(new TermsModel(NotAccepted, SaoPaulo, error));

        ShouldHaveTheText(page);
        page.Text.Should().Contain(error);
        Panel.SendingOf(page.Button(Accept)).Fields.Should().Contain("versao", "1");
    }

    [Fact]
    public void Aceita_a_pagina_tem_o_texto_e_quem_aceitou_sem_formulario()
    {
        var page = Draw(new TermsModel(ByAna, SaoPaulo));

        ShouldHaveTheText(page);
        page.Text.Should().Contain("Aceito por Ana em 01/01/2030, às 09h00.");
        page.All("form, input, button").Should().BeEmpty();
    }

    [Theory]
    [InlineData("2030-01-02T02:05:00Z", SaoPaulo, "01/01/2030, às 23h05.")]
    [InlineData("2030-01-01T12:00:00Z", "America/Manaus", "01/01/2030, às 08h00.")]
    public void A_data_e_a_hora_do_aceite_sao_as_do_bar(string at, string zone, string shown)
    {
        var terms = ByAna with { AcceptedAt = DateTimeOffset.Parse(at, CultureInfo.InvariantCulture) };

        Draw(new TermsModel(terms, zone)).Text.Should().Contain($"Aceito por Ana em {shown}");
    }

    [Fact]
    public void O_nome_de_quem_aceitou_aparece_como_texto()
    {
        var page = Draw(new TermsModel(ByAna with { AcceptedBy = "<script>alert(1)</script>" }, SaoPaulo));

        page.Text.Should().Contain("Aceito por <script>alert(1)</script> em 01/01/2030");
        page.Html.Should().NotContain("<script>alert");
    }

    [Fact]
    [Trait("Spec", "SPEC-0049:UT-02")]
    public void So_com_aceite_a_pagina_tem_o_link_de_volta_aos_ajustes()
    {
        const string Back = "Voltar aos ajustes";

        Draw(new TermsModel(NotAccepted, SaoPaulo)).Text.Should().NotContain(Back);
        Draw(new TermsModel(ByAna, SaoPaulo)).All("a").Should().ContainSingle(link => Panel.TextOf(link) == Back)
            .Which.GetAttribute("href").Should().Be("/admin/ajustes");
    }

    private Panel Draw(TermsModel model) => Panel.Of(Render<TermsPage>(parameters => parameters.Add(page => page.Model, model)));

    private static void ShouldHaveTheText(Panel page)
    {
        page.All("h1").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Antes de começar");
        page.All("p").Select(Panel.TextOf).Should().Contain(Intro);
        page.All("li").Select(Panel.TextOf).Should().Equal(Items.Select(item => $"{item.Topic} {item.Text}"));
        page.All("li strong, li b").Select(Panel.TextOf).Should().Equal(Items.Select(item => item.Topic));
        var link = page.All("a").Should().ContainSingle(a => string.Equals(a.TextContent.Trim(), "Termos do YouTube", StringComparison.Ordinal)).Subject;
        link.GetAttribute("href").Should().Be("https://www.youtube.com/t/terms?gl=BR&hl=pt-BR");
    }

    // O rótulo ligado por for ou por estar em volta.
    private static string? LabelOf(Panel page, IElement box) =>
        (box.Closest("label") ?? page.All("label").SingleOrDefault(label => box.Id is { } id && string.Equals(label.GetAttribute("for"), id, StringComparison.Ordinal)))
            is { } found ? Panel.TextOf(found) : null;
}
