using AngleSharp.Dom;
using AwesomeAssertions;
using Bunit;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Admin;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>"Gêneros que o bar toca" e a caixa das músicas do YouTube de qualquer gênero, na página "Ajustes" (SPEC-0057, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0057:UT-02")]
public sealed class SettingsGenresTests : AdminTestContext
{
    private const string Legend = "Gêneros que o bar toca";
    private const string GroupHelp = "Sem nenhum marcado, o bar toca de tudo.";
    private const string AnyGenreLabel = "Aceitar também músicas do YouTube, de qualquer gênero";
    private const string AnyGenreHelp =
        "O Juker não sabe o gênero dos vídeos do YouTube. Com gêneros marcados acima e esta caixa desmarcada, a busca no YouTube e o link "
        + "ficam desligados.";

    private const string EmptySearch = "Nenhuma música do catálogo é dos gêneros marcados. A busca do cliente está vazia.";
    private const string OneWithoutGenre =
        "1 música do catálogo está sem gênero e não aparece na busca. Avise quem instalou o Juker.";

    private const string TwoWithoutGenre =
        "2 músicas do catálogo estão sem gênero e não aparecem na busca. Avise quem instalou o Juker.";

    private const Genres RockAndBlues = Genres.Rock | Genres.BluesJazz;

    private static readonly VenueInfo Rock = new(new VenueId(Guid.Empty), "rock", "Bar do Rock");
    private static readonly VenueRules Rules = new() { ComandaMin = 1, ComandaMax = 300 };
    private static readonly Dictionary<string, string[]> NoErrors = new(StringComparer.Ordinal);

    [Fact]
    public void Cada_genero_e_uma_caixa_do_grupo_com_o_numero_de_musicas_e_as_em_vigor_vem_marcadas()
    {
        // Dado um número diferente em cada gênero, e zero no último antes do Blues e jazz
        var counts = Counts(
            withoutGenre: 0,
            (Genres.Rock, 120), (Genres.Pop, 11), (Genres.Sertanejo, 12), (Genres.Samba, 13), (Genres.Mpb, 14), (Genres.Forro, 15),
            (Genres.Funk, 16), (Genres.Rap, 17), (Genres.Electronic, 18), (Genres.Reggae, 19), (Genres.Axe, 20), (Genres.Brega, 21),
            (Genres.BluesJazz, 1));

        var panel = Draw(Rules with { Genres = RockAndBlues }, counts);

        // Então o grupo tem nome e ajuda, e as 14 caixas estão dentro dele, na ordem da lista
        var group = panel.All("fieldset").Should().ContainSingle(
            fieldset => fieldset.QuerySelector("legend") != null && Panel.TextOf(fieldset.QuerySelector("legend")!) == Legend,
            "a página tem o grupo {0}", Legend).Subject;
        Panel.TextOf(group).Should().Contain(GroupHelp);
        var boxes = group.QuerySelectorAll("input[name=genero]").ToList();
        boxes.Should().HaveCount(panel.All("input[name=genero]").Count, "nenhuma caixa fica fora do grupo");
        boxes.Should().OnlyContain(box => box.GetAttribute("type") == "checkbox");
        boxes.Select(box => box.GetAttribute("value")).Should().Equal(
            "rock", "pop", "sertanejo", "samba", "mpb", "forro", "funk", "rap", "eletronica", "reggae", "axe", "brega", "gospel", "blues-jazz");
        boxes.Select(box => LabelOf(panel, box)).Should().Equal(
            "Rock (120)", "Pop (11)", "Sertanejo (12)", "Samba e pagode (13)", "MPB (14)", "Forró e piseiro (15)", "Funk (16)",
            "Rap e trap (17)", "Eletrônica (18)", "Reggae (19)", "Axé (20)", "Brega e arrocha (21)", "Gospel (0)", "Blues e jazz (1)");

        // E só as duas em vigor estão marcadas
        Checked(panel).Should().Equal("rock", "blues-jazz");

        // No mesmo formulário das outras regras
        var form = group.Closest("form");
        form.Should().NotBeNull();
        form.GetAttribute("action").Should().Be("/admin/ajustes");
        form.QuerySelectorAll("input[name=votosTirar]").Should().ContainSingle();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_caixa_do_YouTube_diz_se_o_bar_aceita_qualquer_genero_com_o_rotulo_e_a_ajuda_ligados_a_ela(bool ofAnyGenre)
    {
        var panel = Draw(Rules with { Genres = Genres.Rock, ExternalSongsOfAnyGenre = ofAnyGenre }, Counts(0, (Genres.Rock, 120)));

        var box = panel.All("input[name=qualquerGenero]").Should().ContainSingle("a página tem a caixa").Subject;
        (box.GetAttribute("type"), box.GetAttribute("value")).Should().Be(("checkbox", "1"));
        box.HasAttribute("checked").Should().Be(ofAnyGenre);

        // O rótulo é só o nome: a ajuda, dentro dele, seria lida duas vezes
        LabelOf(panel, box).Should().Be(AnyGenreLabel);
        var help = panel.All("[id]").Should()
            .ContainSingle(text => string.Equals(text.Id, box.GetAttribute("aria-describedby"), StringComparison.Ordinal), "a caixa cita a ajuda").Subject;
        Panel.TextOf(help).Should().Be(AnyGenreHelp);

        // E vem depois do grupo: a ajuda fala dos gêneros marcados acima
        var form = box.Closest("form");
        form.Should().NotBeNull();
        form.QuerySelectorAll("input[name]").Select(input => input.GetAttribute("name")).SkipWhile(name => name is not "karaoke")
            .Should().Equal(["karaoke", .. Enumerable.Repeat("genero", 14), "qualquerGenero"]);
    }

    // Os gêneros em vigor, quantas músicas de Rock, de Blues e jazz e sem gênero, e os avisos que a página mostra. Sempre há um samba.
    [Theory]
    [InlineData(RockAndBlues, 0, 0, 0, EmptySearch)]
    [InlineData(RockAndBlues, 0, 0, 1, EmptySearch, OneWithoutGenre)]
    [InlineData(RockAndBlues, 0, 0, 2, EmptySearch, TwoWithoutGenre)]
    [InlineData(RockAndBlues, 1, 0, 1, OneWithoutGenre)]
    [InlineData(RockAndBlues, 0, 1, 2, TwoWithoutGenre)]
    [InlineData(RockAndBlues, 1, 1, 0)]
    [InlineData(Genres.Rock, 0, 1, 0, EmptySearch)]
    [InlineData(Genres.None, 0, 0, 0)]
    [InlineData(Genres.None, 0, 0, 2)]
    public void Os_avisos_do_catalogo_so_aparecem_com_genero_em_vigor(
        Genres inForce, int rock, int blues, int withoutGenre, params string[] expected)
    {
        var counts = Counts(withoutGenre, (Genres.Rock, rock), (Genres.BluesJazz, blues), (Genres.Samba, 1));

        var panel = Draw(Rules with { Genres = inForce }, counts);

        panel.All("input[name=genero]").Should().HaveCount(14);
        string[] all = [EmptySearch, OneWithoutGenre, TwoWithoutGenre];
        all.Where(notice => panel.Text.Contains(notice, StringComparison.Ordinal)).Should().Equal(expected);

        // E nenhum aviso com outro número nem pela metade
        CountOf(panel.Text, "sem gênero").Should().Be(withoutGenre > 0 && inForce != Genres.None ? 1 : 0);
        CountOf(panel.Text, "A busca do cliente está vazia").Should().Be(expected.Contains(EmptySearch, StringComparer.Ordinal) ? 1 : 0);
    }

    [Fact]
    public async Task Com_erro_em_outro_campo_as_caixas_voltam_como_a_pessoa_deixou_e_os_avisos_sao_do_que_esta_em_vigor()
    {
        // Dado o formulário com dois gêneros, um que não existe e a caixa do YouTube, num bar que toca só Gospel
        var form = await BindAsync(("nome", "B"), ("genero", new(["rock", "blues-jazz", "xyz"])), ("qualquerGenero", "1"));
        var inForce = Rules with { Genres = Genres.Gospel };

        // Quando a página volta com o erro do nome, e o catálogo só tem rock
        var panel = Draw(inForce, Counts(withoutGenre: 0, (Genres.Rock, 120)), form, nameof(VenueSettings.Name));

        // Então os dois que a pessoa marcou continuam marcados, e o bar, que ainda não mudou, está com a busca vazia
        Checked(panel).Should().Equal("rock", "blues-jazz");
        panel.All("input[name=qualquerGenero]").Should().ContainSingle().Which.HasAttribute("checked").Should().BeTrue();
        panel.Text.Should().Contain(EmptySearch);

        // E o contrário: desmarcar tudo, com erro, não apaga o aviso nem marca nada
        var cleared = Draw(inForce, Counts(withoutGenre: 1, (Genres.Rock, 120)), await BindAsync(("nome", "B")), nameof(VenueSettings.Name));
        Checked(cleared).Should().BeEmpty();
        cleared.All("input[name=qualquerGenero]").Should().ContainSingle().Which.HasAttribute("checked").Should().BeFalse();
        cleared.Text.Should().ContainAll(EmptySearch, OneWithoutGenre);
    }

    [Fact]
    public async Task O_que_foi_marcado_vira_a_regra_do_bar_e_o_genero_que_nao_existe_fica_de_fora()
    {
        var two = (await BindAsync(("genero", new(["blues-jazz", "xyz", "rock"])), ("qualquerGenero", "1"))).ToSettings();
        (two.Genres, two.ExternalSongsOfAnyGenre).Should().Be((RockAndBlues, true));

        // Nenhuma caixa: o bar toca de tudo
        var none = (await BindAsync()).ToSettings();
        (none.Genres, none.ExternalSongsOfAnyGenre).Should().Be((Genres.None, false));
    }

    [Fact]
    public void Cada_uma_das_duas_regras_troca_o_resumo_do_que_a_pagina_mostrou()
    {
        string[] all =
        [
            SeenIn(Draw(Rules)),
            SeenIn(Draw(Rules with { Genres = Genres.Rock })),
            SeenIn(Draw(Rules with { Genres = Genres.BluesJazz })),
            SeenIn(Draw(Rules with { Genres = RockAndBlues })),
            SeenIn(Draw(Rules with { ExternalSongsOfAnyGenre = true })),
            SeenIn(Draw(Rules with { Genres = Genres.Rock, ExternalSongsOfAnyGenre = true })),
        ];

        all.Should().OnlyHaveUniqueItems("quem salva por cima da mudança de outra pessoa recebe o aviso da SPEC-0050");
    }

    private static string SeenIn(Panel panel) =>
        panel.All("input[name=visto]").Should().ContainSingle().Subject.GetAttribute("value") ?? "";

    /// <summary>Os valores das caixas de gênero marcadas, na ordem da tela.</summary>
    private static IReadOnlyList<string?> Checked(Panel panel) =>
        [.. panel.All("input[name=genero]").Where(box => box.HasAttribute("checked")).Select(box => box.GetAttribute("value"))];

    /// <summary>O que se lê no rótulo da caixa, que é o único dela: tocar nele marca a caixa.</summary>
    private static string LabelOf(Panel panel, IElement box)
    {
        var labels = panel.All("label").Where(label => label.Contains(box)
            || (box.Id is { Length: > 0 } id && string.Equals(label.GetAttribute("for"), id, StringComparison.Ordinal)));
        return Panel.TextOf(labels.Should().ContainSingle("a caixa {0} tem um rótulo", box.GetAttribute("value")).Subject);
    }

    private static int CountOf(string text, string part) => text.Split(part).Length - 1;

    // Os 14, também com 0, como o catálogo responde.
    private static GenreCounts Counts(int withoutGenre, params (Genres Genre, int Songs)[] songs) => new(
        GenreList.All.ToDictionary(genre => genre.Genre, genre => songs.SingleOrDefault(song => song.Genre == genre.Genre).Songs),
        withoutGenre);

    // O formulário como chega do navegador.
    private static async Task<SettingsForm> BindAsync(params (string Name, StringValues Values)[] fields)
    {
        var http = new DefaultHttpContext();
        http.Request.Form = new FormCollection(fields.ToDictionary(field => field.Name, field => field.Values, StringComparer.Ordinal));
        return await SettingsForm.BindAsync(http);
    }

    /// <param name="rules">As regras em vigor.</param>
    /// <param name="counts">O catálogo visto por este bar.</param>
    /// <param name="form">O que foi digitado, ou nulo para a página que acabou de abrir.</param>
    /// <param name="wrong">O campo com erro, ou nulo.</param>
    private Panel Draw(VenueRules rules, GenreCounts? counts = null, SettingsForm? form = null, string? wrong = null) =>
        Panel.Of(Render<SettingsPage>(parameters => parameters.Add(page => page.Model, new SettingsModel
        {
            Form = form ?? SettingsForm.Of(Rock, rules),
            Genres = rules.Genres,
            Counts = counts ?? Counts(withoutGenre: 0),
            Errors = wrong is null ? NoErrors : new(StringComparer.Ordinal) { [wrong] = ["Escreva o nome do bar, de 2 a 60 letras."] },
            Banned = [],
            TvConnected = false,
        })));
}
