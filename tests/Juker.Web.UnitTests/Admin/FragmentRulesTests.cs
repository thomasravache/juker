using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>O que o trecho ao vivo exige do HTML, que é trocado a cada 3 s com a pessoa mexendo (SPEC-0048).</summary>
[Trait("Category", "Unit")]
public sealed partial class FragmentRulesTests : AdminTestContext
{
    // 60 pedidos de 20 comandas, a mesma comanda tocando, tudo pausado e três bloqueadas: a tela mais cheia que existe.
    private static readonly NowModel Full = (Bar.Quiet with { BlockedComandas = [31, 32, 33], HasHousePlaylist = false })
        .Playing(Bar.Request(1, "Música que toca"))
        .Waiting([.. Enumerable.Range(0, 60).Select(number => Bar.Request((number % 20) + 1, $"Música {number}"))])
        .Paused(TimeSpan.FromMinutes(3));

    public static TheoryData<bool> BothWays => [true, false];

    [Theory]
    [MemberData(nameof(BothWays))]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Todo_botao_e_toda_pergunta_tem_id_e_nenhum_id_se_repete_com_60_pedidos(bool accepting)
    {
        var panel = DrawPage(accepting ? Full : Full.NotAccepting(), banned: Bar.House("Tempo Perdido").Media);
        panel.Waiting().Should().HaveCount(60);

        // Os da pergunta ficam de fora: com ela aberta, nada é trocado.
        panel.All("button, a, dialog").Where(element => element.Matches("dialog") || element.Closest("dialog") is null)
            .Where(element => string.IsNullOrEmpty(element.Id)).Select(element => element.OuterHtml).Should().BeEmpty("todo id é fixo");
        panel.All("[id]").GroupBy(element => element.Id, StringComparer.Ordinal).Where(group => group.Count() > 1)
            .Select(group => group.Key).Should().BeEmpty("com ids repetidos, o foco e a pergunta vão para a música errada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void O_id_dos_botoes_de_um_pedido_nao_muda_quando_a_fila_anda()
    {
        var (first, second) = (Bar.Request(12, "Evidências"), Bar.Request(7, "Boate Azul"));

        var before = DrawFragment(Bar.Quiet.Waiting(first, second)).Waiting();
        var after = DrawFragment(Bar.Quiet.Playing(first).Waiting(second)).Waiting();

        IdsOf(after[0]).Should().HaveCountGreaterThanOrEqualTo(3).And.Equal(IdsOf(before[1]), "o foco fica no pedido em que estava");
        IdsOf(after[0]).Should().NotIntersectWith(IdsOf(before[0]));
    }

    [Theory]
    [MemberData(nameof(BothWays))]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Todo_formulario_diz_para_onde_vai_e_todo_botao_envia_uma_vez_so_e_nasce_ligado(bool accepting)
    {
        var panel = DrawPage(accepting ? Full : Full.NotAccepting(), banned: Bar.House("Tempo Perdido").Media);

        var forms = panel.All("form:not([method='dialog'])");
        forms.Should().HaveCountGreaterThan(180);
        forms.Should().OnlyContain(form => Action().IsMatch(form.GetAttribute("action") ?? ""), "sem action, o envio iria para o trecho");
        forms.Should().OnlyContain(form => form.GetAttribute("method") == "post");

        var buttons = forms.SelectMany(form => form.QuerySelectorAll("button")).ToList();
        buttons.Should().HaveSameCount(forms).And.OnlyContain(button => button.HasAttribute("data-once"));
        panel.All("[disabled]").Should().BeEmpty("com um botão desligado pelo servidor, o trecho não troca mais");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Cada_formulario_que_pergunta_tem_a_propria_pergunta_dentro_do_trecho()
    {
        var panel = DrawFragment(Full);

        var asking = panel.All("form[data-confirm]");
        asking.Should().HaveCount(1 + (2 * 61), "Recomeçar a fila e, em cada música, Não tocar mais aqui e Bloquear comanda");
        foreach (var form in asking)
        {
            panel.QuestionOf(form.QuerySelector("button")!).Should().NotBeNull();
        }

        // A pergunta fica fora do formulário que a abre, senão o navegador jogaria fora o dela
        panel.All("dialog").Should().OnlyContain(dialog => dialog.Closest("form") == null && dialog.QuerySelector("form") != null);
        panel.All("dialog[open]").Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Vermelho_so_em_Bloquear_e_em_Recomecar_a_fila()
    {
        var red = DrawPage(Full).All("button.button-danger").Select(Panel.TextOf).Distinct(StringComparer.Ordinal).ToList();

        red.Should().Contain(["Bloquear", "Bloquear comanda 1", "Recomeçar a fila"]);
        red.Should().OnlyContain(name => name == "Recomeçar a fila" || name.StartsWith("Bloquear", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void Titulo_e_artista_com_HTML_aparecem_como_texto_tambem_na_pergunta_e_no_aviso()
    {
        const string Hostile = "\"'><script>alert(1)</script><img src=x onerror=alert(1)> & cia";
        QueueItem Named(QueueItem item) => item with { Media = item.Media with { Title = Hostile, Artist = Hostile } };
        var model = Bar.Quiet.Playing(Named(Bar.Request(12, "A"))).Waiting(Named(Bar.Request(7, "B")));

        var panel = DrawPage(model, banned: Named(Bar.House("C")).Media);

        foreach (var part in new[] { panel.Section("Tocando agora"), panel.Waiting()[0] })
        {
            CountOf(Hostile, Panel.TextOf(part)).Should().BeGreaterThanOrEqualTo(2, "o título e o artista");
            Panel.QuestionText(panel.QuestionOf(Panel.ButtonIn(part, "Não tocar mais aqui"))!)
                .Should().Be($"Tirar “{Hostile}” do Juker neste bar?");
        }

        panel.Text.Should().Contain($"“{Hostile}” não toca mais aqui.");
        panel.All("script:not([src])").Should().BeEmpty();
        panel.All("img").Should().OnlyContain(image => image.GetAttribute("src") != "x");
        panel.All("*").SelectMany(element => element.Attributes).Where(attribute => attribute.Name.StartsWith("on", StringComparison.Ordinal))
            .Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:UT-03")]
    public void O_trecho_da_pagina_e_o_mesmo_da_rota_e_o_resto_fica_fora_dele()
    {
        var page = DrawPage(Full, error: "Comanda inválida.");
        var fragment = DrawFragment(Full);

        var live = page.All("[data-live]").Should().ContainSingle().Subject;
        live.GetAttribute("data-live").Should().Be("/admin/trecho");
        live.GetAttribute("data-every").Should().Be("3");
        fragment.Waiting().Should().HaveCount(60);
        Panel.TextOf(live).Should().EndWith(fragment.Text);

        fragment.Text.Should().NotContainAny("Bar do Rock", "Sair", "Comanda inválida.", "Bloquear comanda nº", "Vídeos do YouTube");
        page.Text.Should().ContainAll("Bar do Rock", "Sair", "Bloquear comanda nº", "Vídeos do YouTube");
        page.All("[role='alert']").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Comanda inválida.");
        page.Text.IndexOf("Comanda inválida.", StringComparison.Ordinal).Should().BeLessThan(page.Text.IndexOf("Código da TV", StringComparison.Ordinal));
    }

    private static List<string> IdsOf(IElement row) => [.. row.QuerySelectorAll("button").Where(button => button.Closest("dialog") is null).Select(button => button.Id!)];

    private static int CountOf(string part, string text) => text.Split(part).Length - 1;

    [GeneratedRegex("^/admin/[a-z]+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Action();
}
