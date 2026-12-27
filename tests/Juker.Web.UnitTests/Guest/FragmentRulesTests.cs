using AngleSharp.Dom;
using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>O que o trecho ao vivo exige do HTML, que é trocado a cada 4 s com a pessoa mexendo (SPEC-0048).</summary>
[Trait("Category", "Unit")]
public sealed class FragmentRulesTests : GuestTestContext
{
    // A tela mais cheia que existe: a comanda tocando, com três esperando, e mais 40 na fila.
    private static readonly GuestModel Full = Night.Quiet
        .Playing(Night.Request(12, "Música que toca", device: Night.Mine))
        .Waiting(
        [
            .. Enumerable.Range(1, 3).Select(number => Night.Request(12, $"Minha {number}", device: Night.Mine)),
            .. Enumerable.Range(1, 40).Select(number => Night.Request(100 + number, $"Música {number}")),
        ]);

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void Todo_botao_e_toda_pergunta_tem_id_e_nenhum_id_se_repete()
    {
        var screen = DrawQueue(Full, [Night.Finished("Evidências", FinishReason.Played)], Full.Queue.Next[0].RequestId);
        screen.All("[data-live] button").Should().NotBeEmpty();

        // Os da pergunta ficam de fora: com ela aberta, nada é trocado.
        screen.All("[data-live] button, [data-live] a, [data-live] dialog").Where(element => element.Matches("dialog") || element.Closest("dialog") is null)
            .Where(element => string.IsNullOrEmpty(element.Id)).Select(element => element.OuterHtml).Should().BeEmpty("todo id é fixo");
        screen.All("[id]").GroupBy(element => element.Id, StringComparer.Ordinal).Where(group => group.Count() > 1)
            .Select(group => group.Key).Should().BeEmpty("com ids repetidos, o foco e a pergunta vão para a música errada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void O_id_do_botao_de_um_pedido_nao_muda_quando_a_fila_anda()
    {
        var (first, second) = (Night.Request(12, "Evidências", device: Night.Mine), Night.Request(12, "Boate Azul", device: Night.Mine));

        var before = DrawFragment(Night.Quiet.Waiting(first, second)).Rows("Suas músicas").Select(IdOfRemove).ToList();
        var after = DrawFragment(Night.Quiet.Playing(first).Waiting(second)).Rows("Suas músicas").Select(IdOfRemove).ToList();

        before.Should().HaveCount(2).And.OnlyHaveUniqueItems().And.NotContainNulls();
        after.Should().Equal([before[1]], "o foco fica no pedido em que estava");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void Todo_formulario_diz_para_onde_vai_e_todo_botao_envia_uma_vez_so_e_nasce_ligado()
    {
        var screen = DrawFragment(Full);

        var forms = screen.All("form:not([method='dialog'])");
        forms.Should().HaveCount(3, "um Remover por pedido deste aparelho que espera");
        forms.Select(form => form.GetAttribute("action")).Should()
            .Equal(Full.Queue.Next.Take(3).Select(item => $"/b/rock/pedidos/{item.RequestId}/remover"), "sem action, o envio iria para o trecho");
        forms.SelectMany(form => form.QuerySelectorAll("button")).Should().HaveCount(3).And.OnlyContain(button => button.HasAttribute("data-once"));
        screen.All("[disabled]").Should().BeEmpty("com um botão desligado pelo servidor, o trecho não troca mais");

        // A pergunta fica fora do formulário que a abre, senão o navegador jogaria fora o dela
        screen.All("dialog").Should().HaveCount(3).And.OnlyContain(dialog => dialog.Closest("form") == null && dialog.QuerySelector("form") != null);
        screen.All("dialog[open]").Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void Titulo_e_artista_com_HTML_aparecem_como_texto_tambem_na_pergunta()
    {
        const string Hostile = "\"'><script>alert(1)</script><img src=x onerror=alert(1)> & cia";
        QueueItem Named(QueueItem item) => item with { Media = item.Media with { Title = Hostile, Artist = Hostile } };
        var finished = Night.Finished("C", FinishReason.Played);
        var model = Night.Quiet.Playing(Named(Night.Request(7, "A"))).Waiting(Named(Night.Request(12, "B", device: Night.Mine)));

        var screen = DrawQueue(model, [finished with { Media = finished.Media with { Title = Hostile, Artist = Hostile } }]);

        foreach (var section in new[] { "Tocando agora", "Suas músicas", "Já passaram", "Próximas" })
        {
            GuestScreen.TextOf(screen.Section(section)).Split(Hostile).Should().HaveCountGreaterThanOrEqualTo(3, "o título e o artista em {0}", section);
        }

        GuestScreen.QuestionText(screen.QuestionOf(screen.Button("Remover"))!).Should().Be($"Tirar “{Hostile}” da fila?");
        screen.All("script:not([src])").Should().BeEmpty();
        screen.All("img").Should().OnlyContain(image => image.GetAttribute("src") != "x");
        screen.All("*").SelectMany(element => element.Attributes).Where(attribute => attribute.Name.StartsWith("on", StringComparison.Ordinal))
            .Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void O_codigo_do_aparelho_nao_aparece_na_tela()
    {
        var html = DrawQueue(Full).Html;

        html.Should().Contain("Minha 1");
        html.Should().NotContain(Night.Mine.ToString()).And.NotContain(Night.Mine.ToString("N"));
        html.Should().NotContain(Full.Queue.Next[10].DeviceId!.Value.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void O_trecho_da_pagina_e_o_mesmo_da_rota_e_o_resto_fica_fora_dele(bool isNew)
    {
        Guid? request = isNew ? Full.Queue.Next[0].RequestId : null;
        const string Refused = "Essa música não está mais esperando.";

        var page = DrawQueue(Full, newRequest: request, error: Refused);
        var fragment = DrawFragment(Full, newRequest: request);

        var live = page.All("[data-live]").Should().ContainSingle().Subject;
        live.GetAttribute("data-live").Should().Be(isNew ? $"/b/rock/fila/trecho?novo={request}" : "/b/rock/fila/trecho");
        live.GetAttribute("data-every").Should().Be("4");
        fragment.Rows("Próximas").Should().HaveCount(30);
        GuestScreen.TextOf(live).Should().EndWith(fragment.Text);

        fragment.All("header, nav").Should().BeEmpty();
        fragment.Text.Should().NotContainAny("Bar do Rock", "Sair", "Buscar", Refused, GuestTexts.Credit);
        page.Text.Should().ContainAll("Bar do Rock", "Comanda 12", "Sair", GuestTexts.Credit);
        GuestScreen.SendingOf(page.Button("Sair")).Action.Should().Be("/b/rock/sair");
        page.All("nav a").Select(link => (GuestScreen.TextOf(link), link.GetAttribute("href")))
            .Should().Equal(("Buscar", "/b/rock/buscar"), ("Fila", "/b/rock/fila"), ("Minhas", "/b/rock/minhas"));
        page.All("[role='alert']").Should().ContainSingle().Which.TextContent.Trim().Should().Be(Refused);
        page.Text.IndexOf(Refused, StringComparison.Ordinal).Should().BeLessThan(page.Text.IndexOf("Tocando agora", StringComparison.Ordinal));
    }

    private static string? IdOfRemove(IElement row) => GuestScreen.ButtonIn(row, "Remover").Id;
}
