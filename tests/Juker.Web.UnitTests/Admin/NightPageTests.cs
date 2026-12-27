using AngleSharp.Dom;
using AwesomeAssertions;
using Bunit;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A página "Resumo da noite" (SPEC-0039, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class NightPageTests : AdminTestContext
{
    private const string SilenceNote = "Conta o tempo entre uma música e a seguinte, quando passa de 10 segundos.";
    private const string StalledNote = "Pausa, propaganda, internet ou Juker fora do ar.";
    private const string TopSongs = "Mais pedidas";
    private const string Misses = "Procuraram e não acharam";

    private static readonly NightSummary Empty = new()
    {
        Night = new DateOnly(2030, 1, 1),
        FirstNight = new DateOnly(2029, 12, 4),
        LastNight = new DateOnly(2030, 1, 2),
        ComandasRequesting = 0,
        Requests = 0,
        Played = 0,
        Skipped = 0,
        RemovedByVenue = 0,
        Failed = 0,
        HouseSongs = 0,
        LongestSilence = TimeSpan.Zero,
        TotalSilence = TimeSpan.Zero,
        StalledTime = TimeSpan.Zero,
        TopSongs = [],
    };

    private static readonly NightSummary Example = Empty with
    {
        ComandasRequesting = 2,
        Requests = 6,
        Played = 2,
        Skipped = 1,
        RemovedByVenue = 1,
        Failed = 1,
        HouseSongs = 2,
        LongestSilence = new TimeSpan(0, 2, 40),
        TotalSilence = new TimeSpan(0, 2, 55),
        TopSongs =
        [
            new RequestedSong("Evidências", "Chitãozinho & Xororó", 2),
            new RequestedSong("Boate Azul", "Bruno & Marrone", 1),
            new RequestedSong("Fio de Cabelo", "Chitãozinho & Xororó", 1),
            new RequestedSong("Telefone Mudo", "Trio Parada Dura", 1),
            new RequestedSong("Pense em Mim", "Leandro & Leonardo", 1),
        ],
    };

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-05")]
    public void A_noite_de_exemplo_mostra_cada_numero_ligado_ao_nome_dele()
    {
        var panel = Draw(Example, entered: 3, new SearchMiss("legiao urbana", 2), new SearchMiss("raca negra karaoke", 1));

        panel.All("h1").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Resumo da noite");
        panel.Text.Should().Contain("terça-feira, 01/01/2030");
        Lines(panel).Should().Equal(
            ("Comandas que entraram", "3"),
            ("Comandas que pediram", "2 (67% das que entraram)"),
            ("Pedidos", "6"),
            ("Tocadas", "2"),
            ("Puladas", "1"),
            ("Tiradas pelo bar", "1"),
            ("Falharam", "1"),
            ("Da casa", "2"),
            ("Maior silêncio", "2 min 40 s"),
            ("Silêncio no total", $"2 min 55 s {SilenceNote}"),
            ("Música parada no meio", $"Nenhum {StalledNote}"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-05")]
    public void As_duas_listas_saem_em_ordem_e_uma_vez_so_fica_no_singular()
    {
        var panel = Draw(Example, entered: 3, new SearchMiss("legiao urbana", 2), new SearchMiss("raca negra karaoke", 1));

        ItemsOf(panel, TopSongs).Should().SatisfyRespectively(
            first => first.Should().Match("*Evidências*Chitãozinho & Xororó*2 pedidos"),
            second => second.Should().Match("*Boate Azul*Bruno & Marrone*1 pedido"),
            third => third.Should().Match("*Fio de Cabelo*Chitãozinho & Xororó*1 pedido"),
            fourth => fourth.Should().Match("*Telefone Mudo*Trio Parada Dura*1 pedido"),
            fifth => fifth.Should().Match("*Pense em Mim*Leandro & Leonardo*1 pedido"));
        ItemsOf(panel, Misses).Should().SatisfyRespectively(
            first => first.Should().Match("*legiao urbana*2 vezes"),
            second => second.Should().Match("*raca negra karaoke*1 vez"));
        panel.Text.Should().NotContain("Nenhum pedido nesta noite.").And.NotContain("Nenhuma busca sem resultado nesta noite.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-05")]
    public void A_musica_parada_no_meio_sai_em_minutos() =>
        Lines(Draw(Example with { StalledTime = TimeSpan.FromMinutes(38) }, entered: 3))
            .Should().Contain(("Música parada no meio", $"38 min {StalledNote}"));

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-05")]
    public void A_noite_vazia_mostra_zeros_nenhum_e_o_texto_de_cada_lista()
    {
        var panel = Draw(Empty, entered: 0);

        Lines(panel).Should().Equal(
            ("Comandas que entraram", "0"),
            ("Comandas que pediram", "0"),
            ("Pedidos", "0"),
            ("Tocadas", "0"),
            ("Puladas", "0"),
            ("Tiradas pelo bar", "0"),
            ("Falharam", "0"),
            ("Da casa", "0"),
            ("Maior silêncio", "Nenhum"),
            ("Silêncio no total", $"Nenhum {SilenceNote}"),
            ("Música parada no meio", $"Nenhum {StalledNote}"));
        Panel.TextOf(panel.Section(TopSongs)).Should().Be($"{TopSongs} Nenhum pedido nesta noite.");
        Panel.TextOf(panel.Section(Misses)).Should().Be($"{Misses} Nenhuma busca sem resultado nesta noite.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-05")]
    public void Os_links_levam_as_noites_vizinhas_e_somem_nas_pontas()
    {
        // No meio da faixa
        var middle = Draw(Example, entered: 3);
        LinkTo(middle, "Noite anterior").Should().Be("/admin/noite?data=2029-12-31");
        LinkTo(middle, "Noite seguinte").Should().Be("/admin/noite?data=2030-01-02");
        LinkTo(middle, "Voltar para Agora").Should().Be("/admin");

        // Na mais antiga
        var oldest = Draw(Empty with { Night = Empty.FirstNight }, entered: 0);
        LinkTo(oldest, "Noite anterior").Should().BeNull();
        LinkTo(oldest, "Noite seguinte").Should().Be("/admin/noite?data=2029-12-05");
        LinkTo(oldest, "Voltar para Agora").Should().Be("/admin");

        // E na atual
        var current = Draw(Empty with { Night = Empty.LastNight }, entered: 0);
        LinkTo(current, "Noite anterior").Should().Be("/admin/noite?data=2030-01-01");
        LinkTo(current, "Noite seguinte").Should().BeNull();
        LinkTo(current, "Voltar para Agora").Should().Be("/admin");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:UT-05")]
    public void O_titulo_com_marcas_aparece_como_texto()
    {
        const string Title = "<script>alert(1)</script>";

        var panel = Draw(Example with { TopSongs = [new RequestedSong(Title, "Banda <b>Juker</b>", 1)] }, entered: 3);

        ItemsOf(panel, TopSongs).Should().ContainSingle().Which.Should().Match($"*{Title}*Banda <b>Juker</b>*1 pedido");
        panel.All("script").Should().NotContain(script => script.TextContent.Contains("alert", StringComparison.Ordinal));
    }

    private Panel Draw(NightSummary summary, int entered, params SearchMiss[] misses) => Panel.Of(
        Render<NightPage>(parameters => parameters.Add(page => page.Model, new NightModel(summary, entered, misses))));

    /// <summary>O nome e o que vem abaixo dele, de cada linha da lista de nomes e valores.</summary>
    private static List<(string Name, string Text)> Lines(Panel panel)
    {
        var lines = new List<(string Name, string Text)>();
        foreach (var term in panel.All("dl dt"))
        {
            var values = new List<string>();
            for (var next = term.NextElementSibling; next is { LocalName: "dd" }; next = next.NextElementSibling)
            {
                values.Add(Panel.TextOf(next));
            }

            lines.Add((Panel.TextOf(term), string.Join(' ', values)));
        }

        return lines;
    }

    private static IEnumerable<string> ItemsOf(Panel panel, string section) =>
        panel.Section(section).QuerySelectorAll("ol > li").Select(Panel.TextOf);

    private static string? LinkTo(Panel panel, string text) => panel.All("a")
        .SingleOrDefault(link => string.Equals(Panel.TextOf(link), text, StringComparison.Ordinal))?.GetAttribute("href");
}
