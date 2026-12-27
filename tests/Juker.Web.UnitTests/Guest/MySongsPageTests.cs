using AngleSharp.Dom;
using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>O que cada música da tela Minhas mostra e deixa fazer (SPEC-0041, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class MySongsPageTests : GuestTestContext
{
    private const string Again = "Pedir de novo";
    private const string Subtitle = "O que este aparelho pediu aqui nos últimos 30 dias.";
    private const string Empty = "Você ainda não pediu nada aqui.";

    private static readonly string[] States = ["Na fila", "Tocando agora"];

    [Fact]
    [Trait("Spec", "SPEC-0041:UT-01")]
    public void Cada_musica_tem_o_selo_do_tipo_e_so_a_livre_pode_ser_pedida_de_novo()
    {
        // Dado uma música livre de cada tipo, uma que espera e uma que toca
        MediaItem[] free =
        [
            Night.Song("Boate Azul", 4.5, MediaKind.Clip), Night.Song("Evidências", kind: MediaKind.Karaoke),
            Night.Song("Fio de Cabelo", kind: MediaKind.Lyric), Night.Song("Pense em Mim", kind: MediaKind.Live),
            Night.Song("Tempo Perdido", kind: MediaKind.Other),
        ];
        var waiting = Night.Request(7, "Aquarela");
        var playing = Night.Request(30, "Garota de Ipanema");
        var model = Night.Quiet.Playing(playing).Waiting(waiting);

        // Quando a tela é desenhada
        var screen = DrawMySongs(model, error: null, [.. free, waiting.Media, playing.Media]);

        // Então as músicas vêm na ordem recebida, cada uma com o selo dela
        screen.Text.Should().ContainAll("Minhas músicas", Subtitle, GuestTexts.Credit)
            .And.NotContain(Empty);
        var rows = screen.Songs();
        rows.Select(TitleOf).Should().Equal([.. free.Select(song => song.Title), "Aquarela", "Garota de Ipanema"]);
        rows.Select(row => string.Join('+', row.QuerySelectorAll(".badge").Select(GuestScreen.TextOf)))
            .Should().Equal("Clipe", "Karaokê", "Letra", "Ao vivo", "", "Clipe", "Clipe");
        GuestScreen.TextOf(rows[0]).Should().ContainAll("Artista de Boate Azul", "4:30");

        // E só as livres têm botão, com o título no nome
        rows.SelectMany(NamesOfButtons).Should().Equal(free.Select(song => $"{Again} “{song.Title}”"));
        rows.Take(free.Length).Should().AllSatisfy(row => GuestScreen.ButtonsIn(row).Should().ContainSingle().Which.Should().StartWith(Again));
        rows.Select(StateOf).Should().Equal("", "", "", "", "", "Na fila", "Tocando agora");
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:UT-01")]
    public void Pedir_de_novo_manda_a_musica_e_de_onde_saiu_uma_vez_so()
    {
        var song = Night.Song("Evidências");

        var screen = DrawMySongs(Night.Quiet, error: null, song);

        var button = screen.Songs().Should().ContainSingle().Subject.QuerySelector("button");
        button.Should().NotBeNull();
        var (action, fields) = GuestScreen.SendingOf(button!);
        action.Should().Be("/b/rock/pedidos");
        fields.Should().Contain("mediaId", song.MediaId.ToString()).And.Contain("origem", "minhas");
        button!.HasAttribute("data-once").Should().BeTrue();
        button.HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:UT-01")]
    public void Comanda_bloqueada_ve_a_lista_sem_nenhum_botao()
    {
        var waiting = Night.Request(7, "Aquarela");

        var screen = DrawMySongs(Night.Quiet.Waiting(waiting).Blocked(), error: null, Night.Song("Evidências"), waiting.Media);

        screen.Songs().Select(TitleOf).Should().Equal("Evidências", "Aquarela");
        screen.Songs().Select(StateOf).Should().Equal("", "Na fila");
        screen.Buttons.Should().BeEmpty();
        screen.Text.Should().Contain(GuestTexts.Blocked);
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:UT-01")]
    public void Sem_musicas_a_tela_diz_que_nada_foi_pedido()
    {
        var screen = DrawMySongs(Night.Quiet, error: null);

        screen.Text.Should().ContainAll("Minhas músicas", Empty, GuestTexts.Credit);
        screen.Songs().Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:UT-01")]
    public void As_faixas_sao_as_de_Buscar_e_o_erro_fica_no_alto()
    {
        const string Refused = "Essa música não está disponível agora.";
        var model = Night.Quiet.NotAccepting().Paused().WithoutTv().Blocked();
        string[] shown = [Refused, GuestTexts.Blocked, GuestTexts.RequestsPaused, GuestTexts.MusicPaused, GuestTexts.TvOffline, Subtitle, "Artista de Evidências"];

        var screen = DrawMySongs(model, Refused, Night.Song("Evidências"));

        screen.ShownOf(shown).Should().Equal(shown);
        screen.All("[role='alert']").Should().ContainSingle().Which.TextContent.Trim().Should().Be(Refused);
        screen.All("[data-live]").Should().BeEmpty("a página não se atualiza sozinha");
        screen.All("nav a[aria-current]").Select(GuestScreen.TextOf).Should().Equal("Minhas");
    }

    private static string TitleOf(IElement row) => GuestScreen.TextOf(row.QuerySelector(".song-title")!);

    private static IEnumerable<string> NamesOfButtons(IElement row) => row.QuerySelectorAll("button").Select(GuestScreen.NameOf);

    // O que a música diz no lugar do botão, ou vazio.
    private static string StateOf(IElement row) =>
        string.Join('+', States.Where(state => GuestScreen.TextOf(row).Contains(state, StringComparison.Ordinal)));
}
