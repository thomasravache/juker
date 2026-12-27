using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>Os votos na fila do painel e quem votou contra, que só a equipe vê (SPEC-0019, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class VotesTests : AdminTestContext
{
    private const string VotedOut = "Saíram pelos votos";

    [Fact]
    [Trait("Spec", "SPEC-0019:UT-05")]
    public void O_saldo_aparece_ao_lado_da_comanda_quando_nao_e_zero()
    {
        var model = Bar.Quiet.Waiting(
            Bar.Request(7, "Evidências") with { Score = 3 },
            Bar.Request(9, "Boate Azul") with { Score = 0 },
            Bar.Request(30, "Fio de Cabelo") with { Score = -2 });

        var rows = DrawFragment(model).Waiting().Select(Panel.TextOf).ToList();

        rows[0].Should().MatchRegex(@"Comanda 7\b.*Votos: \+3(?!\d)");
        rows[1].Should().Contain("Comanda 9").And.NotContain("Votos");
        rows[2].Should().MatchRegex(@"Comanda 30\b.*Votos: −2(?!\d)");
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:UT-05")]
    public void Cada_pedido_diz_quais_comandas_votaram_contra()
    {
        QueueItem[] waiting = [Bar.Request(7, "Uma"), Bar.Request(8, "Duas"), Bar.Request(9, "Três"), Bar.Request(10, "Nenhuma")];
        int[][] against = [[20], [20, 21], [20, 21, 22]];
        var model = Bar.Quiet.Waiting(waiting) with
        {
            VotesAgainst = [.. waiting.Zip(against, (item, comandas) => Against(item, votedOut: false, comandas))],
        };

        var panel = DrawFragment(model);

        var rows = panel.Waiting().Select(Panel.TextOf).ToList();
        rows[0].Should().MatchRegex(@"Contra: comanda 20(?!\d| e|,)");
        rows[1].Should().MatchRegex(@"Contra: comandas 20 e 21(?!\d)");
        rows[2].Should().MatchRegex(@"Contra: comandas 20, 21 e 22(?!\d)");
        rows[3].Should().NotContain("Contra");
        panel.FindSection(VotedOut).Should().BeNull("todos ainda esperam");
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:UT-05")]
    public void Os_que_sairam_pelos_votos_vem_logo_depois_da_fila()
    {
        var (first, second) = (Bar.Request(7, "Evidências"), Bar.Request(8, "<b>Boate Azul</b>"));
        var model = Bar.Quiet.Waiting(Bar.Request(30, "Fio de Cabelo")) with
        {
            BlockedComandas = [45],
            VotesAgainst = [Against(first, votedOut: true, 20, 21, 22), Against(second, votedOut: true, 23)],
        };

        var panel = DrawFragment(model);

        panel.All("section").Select(section => Panel.TextOf(section.QuerySelector("h2")!))
            .Should().Equal("Tocando agora", "Fila", VotedOut, "Comandas bloqueadas");
        panel.Section(VotedOut).QuerySelectorAll("li").Select(Panel.TextOf).Should().SatisfyRespectively(
            row => row.Should().Contain("Evidências").And.MatchRegex(@"Comanda 7\b.*Contra: comandas 20, 21 e 22(?!\d)"),
            row => row.Should().Contain("<b>Boate Azul</b>").And.MatchRegex(@"Comanda 8\b.*Contra: comanda 23(?!\d| e|,)"));
        panel.Waiting().Should().ContainSingle().Which.TextContent.Should().NotContain("Contra");

        DrawFragment(model with { VotesAgainst = [] }).FindSection(VotedOut).Should().BeNull();
    }

    private static VotesAgainst Against(QueueItem item, bool votedOut, params int[] comandas) =>
        new(item.RequestId, item.Media.Title, item.Comanda!.Value, votedOut, comandas);
}
