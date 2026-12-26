using AngleSharp.Dom;
using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>O que cada música da tela Buscar mostra e deixa fazer (SPEC-0024, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class SearchPageTests : GuestTestContext
{
    private static readonly string[] Badges = ["Clipe", "Karaokê", "Letra", "Ao vivo"];
    private static readonly string[] Actions = ["Pedir", "Na fila", "Tocando agora"];

    [Theory]
    [InlineData(MediaKind.Clip, "Clipe")]
    [InlineData(MediaKind.Karaoke, "Karaokê")]
    [InlineData(MediaKind.Lyric, "Letra")]
    [InlineData(MediaKind.Live, "Ao vivo")]
    [InlineData(MediaKind.Other, null)]
    [Trait("Spec", "SPEC-0024:UT-04")]
    public void O_selo_e_o_do_tipo_e_a_acao_e_a_da_situacao(MediaKind kind, string? badge)
    {
        // Dado uma música deste tipo livre, uma na fila e uma tocando
        var free = Night.Song("Livre", 4.5, kind);
        var waiting = Night.Request(7, "Esperando");
        var playing = Night.Request(30, "No ar");
        waiting = waiting with { Media = waiting.Media with { Kind = kind } };
        playing = playing with { Media = playing.Media with { Kind = kind } };
        var model = Night.Quiet.Playing(playing).Waiting(waiting);

        // Quando a busca as mostra, com a comanda livre e com ela bloqueada
        var open = DrawSearch(model, "musica", error: null, free, waiting.Media, playing.Media);
        var blocked = DrawSearch(model.Blocked(), "musica", error: null, free, waiting.Media, playing.Media);

        // Então o selo é o mesmo nas seis
        open.Songs().Concat(blocked.Songs()).Should().HaveCount(6).And.AllSatisfy(row => BadgesIn(row).Should().Equal(badge is null ? [] : [badge]));

        // E só a livre pode ser pedida, e só pela comanda livre
        ActionsIn(open).Should().Equal("Pedir", "Na fila", "Tocando agora");
        ActionsIn(blocked).Should().Equal("", "Na fila", "Tocando agora");
        blocked.Buttons.Should().NotContain("Pedir").And.NotContain("Sair");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-04")]
    public void Pedir_manda_so_a_musica_e_a_busca_e_so_uma_vez()
    {
        var song = Night.Song("Evidências");

        var screen = DrawSearch(Night.Quiet, "evidencias", error: null, song);

        var button = screen.Button("Pedir");
        var (action, fields) = GuestScreen.SendingOf(button);
        action.Should().Be("/b/rock/pedidos");
        fields.Should().BeEquivalentTo(new Dictionary<string, string>(StringComparer.Ordinal) { ["mediaId"] = song.MediaId.ToString(), ["q"] = "evidencias" });
        button.HasAttribute("data-once").Should().BeTrue();
        button.HasAttribute("disabled").Should().BeFalse();
        GuestScreen.TextOf(screen.Songs().Should().ContainSingle().Subject).Should().ContainAll("Evidências", "Artista de Evidências", "3:00");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-04")]
    public void Sem_miniatura_entra_o_icone()
    {
        var screen = DrawSearch(Night.Quiet, "musica", error: null, Night.Song("Com"), Night.Song("Sem") with { Thumbnail = null });

        screen.Songs().Select(row => (row.QuerySelector("img") is not null, row.QuerySelector("svg.icon, .song > svg") is not null))
            .Should().Equal((true, false), (false, true));
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-04")]
    public void Com_os_pedidos_pausados_o_Pedir_continua_e_as_faixas_vem_na_ordem()
    {
        var model = Night.Quiet.NotAccepting().Paused().WithoutTv();
        string[] bands = [GuestTexts.RequestsPaused, GuestTexts.MusicPaused, GuestTexts.TvOffline];

        var open = DrawSearch(model, "evidencias", error: null, Night.Song("Evidências"));
        var blocked = DrawSearch(model.Blocked(), "evidencias", error: null, Night.Song("Evidências"));

        open.ShownOf([GuestTexts.Blocked, .. bands, "Artista de Evidências", GuestTexts.Credit]).Should().Equal([.. bands, "Artista de Evidências", GuestTexts.Credit]);
        open.Buttons.Should().Contain("Pedir");
        blocked.ShownOf([GuestTexts.Blocked, .. bands]).Should().Equal([GuestTexts.Blocked, .. bands]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-04")]
    public void O_campo_guarda_a_busca_e_o_formulario_dela_diz_para_onde_vai()
    {
        var screen = DrawSearch(Night.Quiet, "evidencias", GuestTexts.RequestsPaused, Night.Song("Evidências"));

        var field = screen.Field("Buscar música ou artista");
        field.GetAttribute("name").Should().Be("q");
        field.GetAttribute("value").Should().Be("evidencias");
        field.GetAttribute("maxlength").Should().Be("80");
        var form = field.Closest("form");
        form.Should().NotBeNull();
        (form!.GetAttribute("method") ?? "get").Should().BeEquivalentTo("get");
        form.GetAttribute("action").Should().Be("/b/rock/buscar", "a tela também sai de /pedidos, quando o pedido é recusado");
        GuestScreen.ButtonsIn(form).Should().Equal("Buscar");
        screen.All("[role='alert']").Should().ContainSingle().Which.TextContent.Trim().Should().Be(GuestTexts.RequestsPaused);
        screen.FindSection("Sugestões da casa").Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-04")]
    public void Sem_busca_vem_as_sugestoes_e_sem_nenhuma_a_parte_some()
    {
        var some = DrawSearch(Night.Quiet, query: null, error: null, Night.Song("Tempo Perdido"));
        var none = DrawSearch(Night.Quiet, query: null, error: null);

        some.Rows("Sugestões da casa").Should().ContainSingle().Which.TextContent.Should().Contain("Tempo Perdido");
        none.FindSection("Sugestões da casa").Should().BeNull();
        none.Field("Buscar música ou artista").Should().NotBeNull();
        none.Text.Should().NotContain("Não achamos").And.Contain(GuestTexts.Credit);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:UT-04")]
    public void Nada_achado_diz_o_que_foi_procurado_mesmo_com_HTML()
    {
        const string Hostile = "\"><script>alert(1)</script> & cia";

        var screen = DrawSearch(Night.Quiet, Hostile, error: null);

        screen.Text.Should().Contain($"Não achamos “{Hostile}” no catálogo do bar. Tente só o nome da música ou do artista.");
        screen.Field("Buscar música ou artista").GetAttribute("value").Should().Be(Hostile);
        screen.All("script:not([src])").Should().BeEmpty();
    }

    private static List<string> BadgesIn(IElement row) =>
        [.. row.QuerySelectorAll(".badge").Select(GuestScreen.TextOf).Where(text => Badges.Contains(text, StringComparer.Ordinal))];

    // O que a música deixa fazer, ou vazio.
    private static List<string> ActionsIn(GuestScreen screen) =>
        [.. screen.Songs().Select(row => string.Join('+', Actions.Where(action => GuestScreen.TextOf(row).Contains(action, StringComparison.Ordinal))))];
}
