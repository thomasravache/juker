using System.Globalization;
using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>As faixas, as partes e os textos da tela Fila em cada situação do bar (SPEC-0024, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class QueueSituationsTests : GuestTestContext
{
    private const string Forecast = "Deve tocar em cerca de";
    private const string Now = "Tocando agora";
    private const string Mine = "Suas músicas";
    private const string Next = "Próximas";
    private const string NoneWaiting = "0 de 3 esperando";

    // Tudo o que a seção 6 pode mostrar nesta tela: o que aparece e não está no esperado reprova.
    private static readonly string[] Everything =
    [
        GuestTexts.Blocked, GuestTexts.RequestsPaused, GuestTexts.MusicPaused, GuestTexts.TvOffline,
        "Pedido feito!", Now, Mine, NoneWaiting, "2 de 3 esperando", Forecast, GuestTexts.LongQueue, GuestTexts.AfterOthers, GuestTexts.MayChange,
        "Já passaram", Next, GuestTexts.FairRule, GuestTexts.EmptyQueue,
    ];

    private static readonly GuestModel Playing = Night.Quiet.Playing(Night.Request(7, "Boate Azul"));

    private static readonly GuestModel Busy = Playing.Waiting(
        Night.Request(30, "Pense em Mim"),
        Night.Request(12, "Evidências", device: Night.Mine),
        Night.Request(12, "Fio de Cabelo", device: Night.Friend));

    private static readonly GuestModel OnlyOthers = Playing.Waiting(Night.Request(30, "Pense em Mim"));

    private static readonly string[] BusyTexts = [Now, Mine, "2 de 3 esperando", Forecast, GuestTexts.AfterOthers, GuestTexts.MayChange, Next, GuestTexts.FairRule];

    private static readonly string[] WithoutForecast = [Now, Mine, "2 de 3 esperando", GuestTexts.AfterOthers, GuestTexts.MayChange, Next, GuestTexts.FairRule];

    private static readonly Dictionary<string, (GuestModel Model, string[] Expected)> Situations = new(StringComparer.Ordinal)
    {
        ["normal"] = (Busy, BusyTexts),
        ["música pausada"] = (Busy.Paused(), [GuestTexts.MusicPaused, .. WithoutForecast]),
        ["TV fora"] = (Busy.WithoutTv(), [GuestTexts.TvOffline, .. WithoutForecast]),
        ["pedidos pausados, com fila"] = (Busy.NotAccepting(), [GuestTexts.RequestsPaused, .. BusyTexts]),
        ["pedidos pausados, fila vazia"] = (Playing.NotAccepting(), [GuestTexts.RequestsPaused, Now, Mine, NoneWaiting]),
        ["fila vazia"] = (Playing, [Now, Mine, NoneWaiting, Next, GuestTexts.FairRule, GuestTexts.EmptyQueue]),
        ["comanda bloqueada, com fila"] = (OnlyOthers.Blocked(), [GuestTexts.Blocked, Now, Next, GuestTexts.FairRule]),
        ["comanda bloqueada, fila vazia"] = (Playing.Blocked(), [GuestTexts.Blocked, Now]),
        ["nenhum pedido da comanda"] = (OnlyOthers, [Now, Mine, NoneWaiting, Next, GuestTexts.FairRule]),
        ["nada tocando"] = (
            Busy with { Queue = Busy.Queue with { Now = null } },
            [Mine, "2 de 3 esperando", Forecast, GuestTexts.AfterOthers, GuestTexts.MayChange, Next, GuestTexts.FairRule]),
        ["nada tocando, fila vazia"] = (Night.Quiet, [Mine, NoneWaiting, Next, GuestTexts.FairRule, GuestTexts.EmptyQueue]),
        ["tudo parado ao mesmo tempo"] = (
            OnlyOthers.Blocked().NotAccepting().Paused().WithoutTv(),
            [GuestTexts.Blocked, GuestTexts.RequestsPaused, GuestTexts.MusicPaused, GuestTexts.TvOffline, Now, Next, GuestTexts.FairRule]),
    };

    public static TheoryData<string> Names => [.. Situations.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void Cada_situacao_mostra_so_os_textos_dela_na_ordem_da_tela(string situation)
    {
        var (model, expected) = Situations[situation];

        var fragment = DrawFragment(model);

        fragment.ShownOf(Everything).Should().Equal(expected);
        DrawQueue(model).ShownOf(Everything).Should().Equal(expected);
    }

    [Theory]
    [InlineData(false, new[] { "Sair" })]
    [InlineData(true, new string[0])]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void O_Sair_so_some_com_a_comanda_bloqueada(bool isBlocked, string[] expected)
    {
        var screen = DrawQueue(OnlyOthers with { IsBlocked = isBlocked });

        screen.ButtonsBesidesVotes.Should().Equal(expected);
        screen.Text.Should().ContainAll("Bar do Rock", "Comanda 12");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void Suas_musicas_traz_as_da_comanda_e_Remover_so_na_deste_aparelho()
    {
        var screen = DrawFragment(Busy);

        var mine = screen.Rows(Mine);
        mine.Should().HaveCount(2);
        GuestScreen.TextOf(mine[0]).Should().ContainAll("2ª", "Evidências", "Artista de Evidências", Forecast).And.NotContain(GuestTexts.AfterOthers);
        GuestScreen.TextOf(mine[1]).Should().ContainAll("3ª", "Fio de Cabelo", "Artista de Fio de Cabelo", GuestTexts.AfterOthers).And.NotContain(Forecast);
        GuestScreen.ButtonsIn(mine[0]).Should().Equal("Remover");
        screen.ButtonsBesidesVotes.Should().Equal("Remover");

        var request = Busy.Queue.Next[1].RequestId;
        var remove = screen.Button("Remover");
        var (action, fields) = GuestScreen.SendingOf(remove);
        action.Should().Be($"/b/rock/pedidos/{request}/remover");
        fields.Should().BeEmpty("a comanda e o aparelho vêm da sessão");
        var question = screen.QuestionOf(remove);
        GuestScreen.QuestionText(question!).Should().Be("Tirar “Evidências” da fila?");
        question!.QuerySelectorAll("button").Select(button => button.TextContent.Trim()).Should().BeEquivalentTo("Remover", "Cancelar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void Proximas_traz_posicao_titulo_artista_e_comanda_e_destaca_as_da_comanda()
    {
        var rows = DrawFragment(Busy).Rows(Next);

        rows.Select(row => row.QuerySelector(".song-title")!.TextContent).Should().Equal("Pense em Mim", "Evidências", "Fio de Cabelo");
        GuestScreen.TextOf(rows[0]).Should().ContainAll("1ª", "Pense em Mim", "Artista de Pense em Mim", "Comanda 30");
        GuestScreen.TextOf(rows[1]).Should().ContainAll("2ª", "Evidências", "Artista de Evidências", "Comanda 12");
        GuestScreen.TextOf(rows[2]).Should().ContainAll("3ª", "Fio de Cabelo", "Comanda 12");
        rows.Select(row => row.QuerySelector(".song-highlight") is not null).Should().Equal(false, true, true);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void Com_36_esperando_aparecem_30_em_Proximas_e_a_da_comanda_mesmo_depois_delas()
    {
        // Dado 36 esperando, com as da comanda na 35ª e na 36ª
        QueueItem[] others = [.. Enumerable.Range(1, 34).Select(number => Night.Request(100 + number, $"Música {number}", minutes: 1))];
        var model = Playing.Waiting(
            [.. others, Night.Request(12, "Evidências", device: Night.Mine), Night.Request(12, "Fio de Cabelo", device: Night.Mine)]);

        // Quando a fila é desenhada
        var screen = DrawFragment(model);

        // Então "Próximas" para na 30ª, e a comanda ainda acha as dela
        screen.Rows(Next).Select(row => row.QuerySelector(".song-title")!.TextContent)
            .Should().Equal(Enumerable.Range(1, 30).Select(number => $"Música {number}"));
        screen.Rows(Mine).Select(GuestScreen.TextOf).Should().SatisfyRespectively(
            first => first.Should().ContainAll("35ª", "Evidências"),
            second => second.Should().ContainAll("36ª", "Fio de Cabelo"));
        screen.Text.Should().Contain("2 de 3 esperando");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void O_limite_de_musicas_e_o_do_bar(int limit)
    {
        var model = Busy with { Rules = Busy.Rules with { MaxPendingPerComanda = limit } };

        GuestScreen.TextOf(DrawFragment(model).Section(Mine)).Should().Contain(string.Create(CultureInfo.InvariantCulture, $"2 de {limit} esperando"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void Tocando_agora_diz_de_quem_e_a_musica()
    {
        var song = Night.Request(3, "Boate Azul");

        GuestScreen.TextOf(DrawFragment(Night.Quiet.Playing(song)).Section(Now)).Should().ContainAll("Boate Azul", "Artista de Boate Azul", "Comanda 3");
        GuestScreen.TextOf(DrawFragment(Night.Quiet.Playing(Night.House("Tempo Perdido"))).Section(Now))
            .Should().ContainAll("Tempo Perdido", "Artista de Tempo Perdido", "Playlist da casa").And.NotContain("Comanda");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-02")]
    public void O_aviso_de_pedido_feito_acompanha_a_posicao_e_some_quando_a_musica_comeca()
    {
        var (other, mine, friend) = (Busy.Queue.Next[0], Busy.Queue.Next[1], Busy.Queue.Next[2]);

        // Enquanto espera, seja qual for o aparelho da comanda
        DrawFragment(Busy, newRequest: mine.RequestId).Text.Should().StartWith("Pedido feito! É a 2ª da fila.");
        DrawFragment(Busy, newRequest: friend.RequestId).Text.Should().StartWith("Pedido feito! É a 3ª da fila.");
        DrawFragment(Playing.Waiting(mine), newRequest: mine.RequestId).Text.Should().StartWith("Pedido feito! É a 1ª da fila.");

        // Outro valor é ignorado: já toca, é de outra comanda, já passou ou não existe
        DrawFragment(Night.Quiet.Playing(mine), newRequest: mine.RequestId).Text.Should().NotContain("Pedido feito!");
        DrawFragment(Busy, newRequest: other.RequestId).Text.Should().NotContain("Pedido feito!");
        var finished = Night.Finished("Evidências", FinishReason.Played);
        DrawFragment(Playing, [finished], finished.RequestId).Text.Should().NotContain("Pedido feito!");
        DrawFragment(Busy, newRequest: Guid.NewGuid()).Text.Should().NotContain("Pedido feito!");
    }
}
