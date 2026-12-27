using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>O saldo e os botões de voto em "Próximas" (SPEC-0019, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class VoteTests : GuestTestContext
{
    private const string Next = "Próximas";
    private const string VoteRule = "Voto muda a ordem dentro da rodada. Não fura a vez de ninguém.";

    private static readonly QueueItem Loved = Night.Request(7, "Evidências") with { Score = 3 };
    private static readonly QueueItem Neutral = Night.Request(9, "Boate Azul") with { Score = 0 };
    private static readonly QueueItem Hated = Night.Request(30, "Fio de Cabelo") with { Score = -2 };

    // O aparelho que vê a tela é da comanda 12.
    private static readonly GuestModel Others = Night.Quiet.Waiting(Loved, Neutral, Hated);

    [Theory]
    [InlineData(0, "false", "1", "false", "-1")]
    [InlineData(1, "true", "0", "false", "-1")]
    [InlineData(-1, "false", "1", "true", "0")]
    [Trait("Spec", "SPEC-0019:UT-05")]
    public void Cada_musica_de_outra_comanda_tem_o_saldo_e_os_dois_botoes_com_o_voto_em_vigor_apertado(
        int vote, string likePressed, string likeSends, string dislikePressed, string dislikeSends)
    {
        // Dado o mesmo voto da comanda nas três, ou nenhum
        var votes = vote == 0 ? [] : Others.Queue.Next.ToDictionary(item => item.RequestId, _ => vote);

        var screen = DrawFragment(Others, votes: votes);

        ShouldShowScores(screen);
        screen.Text.Should().Contain(VoteRule);
        foreach (var (row, item) in screen.Rows(Next).Zip(Others.Queue.Next))
        {
            var buttons = row.QuerySelectorAll("button").ToList();
            buttons.Select(GuestScreen.NameOf).Should().Equal($"Curtir “{item.Media.Title}”", $"Não curtir “{item.Media.Title}”");
            buttons.Select(button => button.GetAttribute("aria-pressed")).Should().Equal(likePressed, dislikePressed);
            foreach (var (button, value) in buttons.Zip([likeSends, dislikeSends]))
            {
                var (action, fields) = GuestScreen.SendingOf(button);
                action.Should().Be($"/b/rock/pedidos/{item.RequestId}/voto");
                fields.Should().Equal(new Dictionary<string, string>(StringComparer.Ordinal) { ["valor"] = value });
            }
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:UT-05")]
    public void A_propria_comanda_ve_so_o_saldo()
    {
        QueueItem[] own = [.. Others.Queue.Next.Select(item => item with { Comanda = 12 })];

        var screen = DrawFragment(Night.Quiet.Waiting(own));

        ShouldShowScores(screen);
        ShouldNotVote(screen);

        // E, com uma de outra comanda no meio, só ela tem os botões
        var mixed = DrawFragment(Night.Quiet.Waiting(own[0], Neutral, own[2]));
        mixed.Rows(Next).Select(row => row.QuerySelectorAll("button").Length).Should().Equal(0, 2, 0);
        mixed.Text.Should().Contain(VoteRule);
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:UT-05")]
    public void A_comanda_bloqueada_ve_so_o_saldo()
    {
        var screen = DrawFragment(Others.Blocked());

        ShouldShowScores(screen);
        ShouldNotVote(screen);
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:UT-05")]
    public void Sem_nada_esperando_nao_ha_frase_do_voto() => DrawFragment(Night.Quiet).Text.Should().NotContain("Voto");

    [Fact]
    [Trait("Spec", "SPEC-0019:UT-05")]
    public void O_pedido_que_saiu_pelos_votos_diz_por_que()
    {
        var screen = DrawFragment(Night.Quiet, [Night.Finished("Boate Azul", FinishReason.VotedOut)]);

        GuestScreen.TextOf(screen.Rows("Já passaram").Should().ContainSingle().Subject)
            .Should().Contain("Boate Azul").And.EndWith("Saiu pelos votos do salão.");
    }

    // Na mesma ordem: +3, 0 e -2, com o sinal de menos, e não o hífen. O "Votos: " fica num elemento só dele, que o CSS esconde.
    private static void ShouldShowScores(GuestScreen screen)
    {
        var rows = screen.Rows(Next);
        rows.Select(row => row.Id).Should().Equal(Others.Queue.Next.Select(item => $"pedido-{item.RequestId}"));
        foreach (var (row, score) in rows.Zip(["+3", "0", "−2"]))
        {
            GuestScreen.TextOf(row).Should().MatchRegex($@"Votos: ?{Regex.Escape(score)}(?!\d)");
            var label = row.QuerySelectorAll("*").Should()
                .ContainSingle(element => element.ChildElementCount == 0 && element.TextContent.Trim() == "Votos:", "ele some da tela sem o saldo").Subject;
            label.ClassList.Should().NotBeEmpty("é uma classe que o esconde de quem vê");
            label.Closest("[aria-hidden], [hidden]").Should().BeNull("o leitor de tela o lê");
        }
    }

    private static void ShouldNotVote(GuestScreen screen)
    {
        screen.Section(Next).QuerySelectorAll("button").Should().BeEmpty();
        screen.Text.Should().NotContain(VoteRule);
    }
}
