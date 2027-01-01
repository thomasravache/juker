using AngleSharp.Dom;
using AwesomeAssertions;
using Bunit;
using Juker.Modules.Catalog.Contracts;
using Juker.Web.Components;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>O "Modo karaokê" e o "Cantar esta" da tela Buscar (SPEC-0017, seção 6), e o bar que não tem karaokê (SPEC-0055).</summary>
[Trait("Category", "Unit")]
public sealed class KaraokeTests : GuestTestContext
{
    private const string Mode = "Modo karaokê";
    private const string Sing = "Cantar esta";
    private const string SearchOutside = "Não achou? Procurar no YouTube";
    private const string SearchKaraokeOutside = "Procurar karaokê no YouTube";
    private const string Suggestions = "Sugestões da casa";
    private const string NoVersion = "Ainda não temos a versão karaokê dessa música. Para ver os clipes, desligue o Modo karaokê.";

    [Theory]
    [InlineData("Evidências (Ao Vivo)", "Evidências")]
    [InlineData("Boate Azul [Clipe Oficial] (2019)", "Boate Azul")]
    [InlineData("Fio de Cabelo (Ao Vivo", "Fio de Cabelo")]
    [InlineData("Fio de Cabelo [Ao Vivo", "Fio de Cabelo")]
    [InlineData("Amor (Remix (2020)) Final", "Amor Final")]
    [InlineData("(Ao Vivo)", "(Ao Vivo)")]
    [InlineData("[2019] (Ao Vivo)", "[2019] (Ao Vivo)")]
    [InlineData("(Ao Vivo) Evidências", "Evidências")]
    [InlineData("(Ao [Vivo) Final", "Final")]
    [InlineData("Evidências) Final", "Evidências) Final")]
    [InlineData("Evidências] Final", "Evidências] Final")]
    [InlineData("Evidências (Ao Vivo)) Final", "Evidências ) Final")]
    [InlineData("Tempo   Perdido", "Tempo Perdido")]
    [InlineData("  Tempo Perdido  ", "Tempo Perdido")]
    [InlineData("\"Doce\" & <b>Menina</b>", "\"Doce\" & <b>Menina</b>")]
    [Trait("Spec", "SPEC-0017:UT-01")]
    public void Cantar_esta_leva_o_titulo_limpo(string title, string expected) => TextToSing(title).Should().Be(expected);

    // Buscar pede duas letras ou números: com menos, o título limpo não procuraria nada.
    [Theory]
    [InlineData("É (Ao Vivo)", "É (Ao Vivo)")]
    [InlineData("(Ao Vivo)", "(Ao Vivo)")]
    [InlineData("É", "É")]
    [InlineData("Evidências (Ao Vivo)", "Evidências")]
    [InlineData("22 (Ao Vivo)", "22")]
    [Trait("Spec", "SPEC-0049:UT-03")]
    public void Se_sobra_menos_de_duas_letras_vale_o_titulo_inteiro(string title, string expected) => TextToSing(title).Should().Be(expected);

    [Fact]
    [Trait("Spec", "SPEC-0017:UT-01")]
    public void O_titulo_comprido_e_cortado_em_80_letras_depois_de_limpo()
    {
        var letters = string.Concat(Enumerable.Repeat("abcdefghij", 10));

        TextToSing(letters).Should().Be(letters[..80]);
        TextToSing($"(Ao Vivo) {letters}").Should().Be(letters[..80]);

        // Só há o que tirar: vale o título inteiro, com o mesmo corte
        TextToSing($"({letters})").Should().Be($"({letters[..79]}");
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:UT-01")]
    public void O_corte_em_80_nao_parte_um_emoji()
    {
        // O emoji ocupa duas posições do texto
        const string Emoji = "🎵";
        var letters = new string('a', 79);

        // Ele cairia metade dentro e metade fora do corte: sai inteiro
        TextToSing(letters + Emoji).Should().Be(letters);
        TextToSing($"{letters}{Emoji} e o resto").Should().Be(letters);

        // E o que cabe até a posição 80 fica inteiro
        TextToSing($"{letters[..78]}{Emoji} e o resto").Should().Be(letters[..78] + Emoji);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("evidencias")]
    [Trait("Spec", "SPEC-0017:UT-03")]
    public void Desligado_so_o_clipe_tem_Cantar_esta_e_ligado_nenhum(string? query)
    {
        // Dado um item livre de cada tipo, e mais dois clipes: um que toca e um que espera
        var free = Enum.GetValues<MediaKind>().Select(kind => Night.Song($"Livre {kind}", kind: kind)).ToList();
        var (playing, waiting) = (Night.Request(7, "No ar"), Night.Request(30, "Esperando"));
        var model = Night.Quiet.Playing(playing).Waiting(waiting);
        MediaItem[] songs = [.. free, playing.Media, waiting.Media];

        // Quando a tela os mostra como resultado e como sugestão
        var off = DrawSearchIn(karaoke: false, model, query, searchesLeft: null, songs);
        var on = DrawSearchIn(karaoke: true, model, query, searchesLeft: null, songs);
        var blocked = DrawSearchIn(karaoke: false, model.Blocked(), query, searchesLeft: null, songs);

        // Então só os clipes têm "Cantar esta", com o modo desligado e a comanda livre
        ToSing(off).Should().Equal("Livre Clip", "No ar", "Esperando");
        ToSing(on).Should().BeEmpty();
        ToSing(blocked).Should().BeEmpty();

        // E o modo não muda o que dá para pedir
        off.Buttons.Count(button => button is "Pedir").Should().Be(free.Count);
        on.Buttons.Count(button => button is "Pedir").Should().Be(free.Count);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:UT-03")]
    public void Cantar_esta_nao_aparece_em_Minhas_nem_no_que_veio_do_YouTube()
    {
        var clip = Night.Song("Evidências");

        DrawMySongs(Night.Quiet, error: null, clip).Text.Should().NotContain(Sing).And.NotContain(Mode);
        DrawResults(Night.Quiet, new ExternalResults(Guid.NewGuid(), "evidencias", [clip], 4, Karaoke: false)).Text.Should().NotContain(Sing);

        // E em Buscar, com a mesma música, aparece
        DrawSearchIn(karaoke: false, Night.Quiet, "evidencias", searchesLeft: null, clip).Text.Should().Contain(Sing);
    }

    [Theory]
    [InlineData(false, "false", "1")]
    [InlineData(true, "true", "0")]
    [Trait("Spec", "SPEC-0017:UT-03")]
    public void O_botao_do_modo_diz_o_estado_e_envia_o_contrario_com_a_busca_da_tela(bool karaoke, string state, string sent)
    {
        const string Typed = "\"evidências\" & cia";

        var searching = DrawSearchIn(karaoke, Night.Quiet, Typed, searchesLeft: 4, Night.Song("Evidências", kind: MediaKind.Karaoke));
        var open = DrawSearchIn(karaoke, Night.Quiet, query: null, searchesLeft: null);

        // Então ele é um botão de verdade, que o teclado alcança e que vale sem JavaScript
        foreach (var screen in new[] { searching, open })
        {
            var button = ModeOf(screen);
            button.LocalName.Should().Be("button");
            button.GetAttribute("type").Should().Be("submit");
            button.HasAttribute("disabled").Should().BeFalse();
            button.GetAttribute("aria-checked").Should().Be(state);
            var (action, fields) = GuestScreen.SendingOf(button);
            action.Should().Be("/b/rock/karaoke");
            fields.Should().Contain("ligado", sent);
            fields.GetValueOrDefault("q", "").Should().Be(screen == searching ? Typed : "");
            fields.Keys.Should().OnlyContain(name => name == "ligado" || name == "q");

            // Num formulário só dele, acima do campo de busca
            var form = button.Closest("form")!;
            GuestScreen.ButtonsIn(form).Should().ContainSingle();
            form.QuerySelectorAll("input:not([type='hidden'])").Should().BeEmpty();
            screen.ShownOf([Mode, "Buscar música ou artista"]).Should().Equal(Mode, "Buscar música ou artista");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:UT-03")]
    public void Ligado_o_botao_ganha_um_sinal_que_se_ve_sem_cor_e_o_nome_continua_o_mesmo()
    {
        var sign = Render<Icon>(parameters => parameters.Add(icon => icon.Name, "check")).Find("svg").InnerHtml.Trim();
        var off = ModeOf(DrawSearchIn(karaoke: false, Night.Quiet, query: null, searchesLeft: null));
        var on = ModeOf(DrawSearchIn(karaoke: true, Night.Quiet, query: null, searchesLeft: null));

        // O sinal é um desenho a mais dentro do botão, e não só uma classe
        DrawingsIn(off).Should().NotContain(sign);
        DrawingsIn(on).Should().Equal(DrawingsIn(off).Append(sign));

        // Quem ouve a tela sabe o estado pelo aria-checked: nenhum desenho entra no nome do botão
        foreach (var button in new[] { off, on })
        {
            GuestScreen.NameOf(button).Should().Be(Mode);
            button.HasAttribute("aria-labelledby").Should().BeFalse();
            button.QuerySelectorAll("svg").Should().OnlyContain(drawing => drawing.GetAttribute("aria-hidden") == "true");
        }

        static List<string> DrawingsIn(IElement button) => [.. button.QuerySelectorAll("svg").Select(drawing => drawing.InnerHtml.Trim())];
    }

    [Theory]
    [InlineData(false, 4, false, true)]
    [InlineData(false, null, false, false)]
    [InlineData(true, 4, false, false)]
    [InlineData(false, 0, false, true)]
    [InlineData(false, 4, true, true)]
    [Trait("Spec", "SPEC-0017:UT-03")]
    public void Ligado_o_YouTube_e_oferecido_para_karaoke_nas_mesmas_condicoes(bool isBlocked, int? left, bool hasSongs, bool isOffered)
    {
        var model = isBlocked ? Night.Quiet.Blocked() : Night.Quiet;
        MediaItem[] songs = hasSongs ? [Night.Song("Evidências", kind: MediaKind.Karaoke)] : [];

        var screen = DrawSearchIn(karaoke: true, model, "evidencias", left, songs);

        // O texto de nada achado é o do modo, e só quando nada foi achado
        screen.Text.Contains(NoVersion, StringComparison.Ordinal).Should().Be(!hasSongs);
        screen.Text.Should().NotContain("Não achamos");

        // E o botão troca só de nome: envia o mesmo texto e mostra a mesma conta
        screen.Buttons.Should().NotContain(SearchOutside);
        screen.Buttons.Contains(SearchKaraokeOutside, StringComparer.Ordinal).Should().Be(isOffered);
        screen.Text.Contains($"Restam {left} de 5 buscas nesta noite.", StringComparison.Ordinal).Should().Be(isOffered);
        if (isOffered)
        {
            var (action, fields) = GuestScreen.SendingOf(screen.Button(SearchKaraokeOutside));
            action.Should().Be("/b/rock/youtube");
            fields.Should().Contain("q", "evidencias");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:UT-03")]
    public void Desligado_os_textos_de_nada_achado_e_do_YouTube_sao_os_de_antes()
    {
        var screen = DrawSearchIn(karaoke: false, Night.Quiet, "evidencias", searchesLeft: 4);

        ModeOf(screen).GetAttribute("aria-checked").Should().Be("false");
        screen.Text.Should().Contain("Não achamos “evidencias” no catálogo do bar.").And.NotContain(NoVersion);
        screen.Buttons.Should().Contain(SearchOutside).And.NotContain(SearchKaraokeOutside);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:UT-03")]
    public void Ligado_sem_sugestao_de_karaoke_a_parte_some_e_sem_busca_nao_ha_aviso()
    {
        var none = DrawSearchIn(karaoke: true, Night.Quiet, query: null, searchesLeft: null);
        var some = DrawSearchIn(karaoke: true, Night.Quiet, query: null, searchesLeft: null, Night.Song("Boemia", kind: MediaKind.Karaoke));

        ModeOf(none).GetAttribute("aria-checked").Should().Be("true");
        none.FindSection(Suggestions).Should().BeNull();
        none.Text.Should().NotContain(NoVersion);
        some.Rows(Suggestions).Should().ContainSingle().Which.TextContent.Should().Contain("Boemia");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("evidencias")]
    [Trait("Spec", "SPEC-0055:UT-03")]
    public void Bar_com_karaoke_tem_o_modo_e_Cantar_esta_e_o_bar_sem_ele_nao_tem_nenhum_dos_dois(string? query)
    {
        var clip = Night.Song("Evidências");

        // Com karaokê, tudo como sempre
        var with = DrawSearchIn(karaoke: false, Night.Quiet, query, searchesLeft: 4, clip);
        ModeOf(with).GetAttribute("aria-checked").Should().Be("false");
        ToSing(with).Should().Equal("Evidências");

        // Sem ele, a tela não fala em karaokê, nem na parte que muda enquanto a pessoa digita
        var model = Night.Quiet.WithoutKaraoke();
        foreach (var screen in new[]
        {
            DrawSearchIn(karaoke: false, model, query, searchesLeft: 4, clip),
            DrawSearchFragment(model, query, searchesLeft: 4, karaoke: false, clip),
        })
        {
            screen.All("[role='switch']").Should().BeEmpty();
            screen.All("form[action$='/karaoke']").Should().BeEmpty();
            screen.Text.Should().NotContainEquivalentOf("karaokê").And.NotContain(Sing);

            // E o clipe continua lá, para pedir
            screen.Songs().Should().ContainSingle();
            screen.Buttons.Should().Contain("Pedir");
        }
    }

    /// <summary>O texto que o "Cantar esta" de um clipe com este título envia, já com o modo ligado.</summary>
    private string TextToSing(string title)
    {
        var screen = DrawSearchIn(karaoke: false, Night.Quiet, "musica", searchesLeft: null, Night.Song(title));
        var (action, fields) = GuestScreen.SendingOf(screen.Button(Sing));
        action.Should().Be("/b/rock/karaoke");
        fields.Keys.Should().BeEquivalentTo("ligado", "q");
        fields["ligado"].Should().Be("1");
        return fields["q"];
    }

    private static IElement ModeOf(GuestScreen screen)
    {
        var button = screen.All("[role='switch']").Should().ContainSingle("a tela tem um botão {0}", Mode).Subject;
        GuestScreen.NameOf(button).Should().Contain(Mode);
        return button;
    }

    // Os títulos das músicas que têm o botão, na ordem da tela.
    private static List<string> ToSing(GuestScreen screen) =>
    [
        .. screen.Songs()
            .Where(row => GuestScreen.ButtonsIn(row).Contains(Sing, StringComparer.Ordinal))
            .Select(row => GuestScreen.TextOf(row.QuerySelector(".song-title")!)),
    ];
}
