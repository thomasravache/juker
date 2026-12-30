using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>O pedaço de Buscar que muda enquanto a pessoa digita (SPEC-0054, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class SearchFragmentTests : GuestTestContext
{
    private const string Summary = "data-resumo";
    private const string SearchOutside = "Não achou? Procurar no YouTube";
    private const string LinkLabel = "Colar link do YouTube";
    private const string NothingFound = "Não achamos “wando” no catálogo do bar. Tente só o nome da música ou do artista.";
    private const string NoKaraoke = "Ainda não temos a versão karaokê dessa música. Para ver os clipes, desligue o Modo karaokê.";

    [Theory]
    [InlineData(1, "1 música")]
    [InlineData(3, "3 músicas")]
    [InlineData(0, "Nenhuma música")]
    [Trait("Spec", "SPEC-0054:UT-02")]
    public void O_resumo_diz_quantas_musicas_apareceram(int count, string expected)
    {
        var fragment = DrawSearchFragment(Night.Quiet, "wando", searchesLeft: 5, songs: SongsUpTo(count));

        SummaryOf(fragment).Should().Be(expected);
        fragment.Songs().Should().HaveCount(count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [Trait("Spec", "SPEC-0054:UT-02")]
    public void Sem_texto_o_resumo_vem_vazio_e_a_lista_e_a_das_sugestoes(int count)
    {
        var fragment = DrawSearchFragment(Night.Quiet, query: null, searchesLeft: 5, songs: SongsUpTo(count));

        SummaryOf(fragment).Should().BeEmpty();
        (fragment.FindSection("Sugestões da casa") is not null).Should().Be(count > 0);
        fragment.Songs().Should().HaveCount(count);
        fragment.Text.Should().NotContain("Não achamos");
        fragment.Buttons.Should().NotContain(SearchOutside);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(null, false)]
    [Trait("Spec", "SPEC-0054:UT-02")]
    public void Nada_achado_traz_o_texto_de_hoje_e_o_botao_do_YouTube_so_com_o_bar_ligado(int? left, bool isOffered)
    {
        var fragment = DrawSearchFragment(Night.Quiet, "wando", left);

        fragment.Text.Should().Contain(NothingFound);
        fragment.Buttons.Contains(SearchOutside, StringComparer.Ordinal).Should().Be(isOffered);
        fragment.Text.Contains("Restam 5 de 5 buscas nesta noite.", StringComparison.Ordinal).Should().Be(isOffered);
        if (isOffered)
        {
            var (action, fields) = GuestScreen.SendingOf(fragment.Button(SearchOutside));
            action.Should().Be("/b/rock/youtube");
            fields.Should().Equal(new Dictionary<string, string>(StringComparer.Ordinal) { ["q"] = "wando" });
        }

        // E, no Modo karaokê, o texto é o do modo
        var karaoke = DrawSearchFragment(Night.Quiet, "wando", left, karaoke: true);
        karaoke.Text.Should().Contain(NoKaraoke).And.NotContain("Não achamos");
        SummaryOf(karaoke).Should().Be("Nenhuma música");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wando")]
    [Trait("Spec", "SPEC-0054:UT-02")]
    public void O_campo_do_link_o_da_busca_e_o_Modo_karaoke_ficam_na_pagina_fora_do_trecho(string? query)
    {
        var songs = SongsUpTo(2);
        var fragment = DrawSearchFragment(Night.Quiet, query, searchesLeft: 5, songs: songs);
        var page = DrawSearchOutside(Night.Quiet, query, searchesLeft: 5, songs);

        // Dado que o trecho tem as músicas, então nada do que a pessoa digita ou liga está nele
        fragment.Songs().Should().HaveCount(2);
        fragment.Text.Should().NotContainAny(LinkLabel, "Buscar música ou artista", "Modo karaokê", Night.VenueName);
        fragment.All("header, nav, input:not([type='hidden']), [role='switch'], [role='status']").Should().BeEmpty();

        // E a página tem os três, também fora do pedaço que é trocado
        page.Field(LinkLabel).Closest($"[{Summary}]").Should().BeNull("um link já digitado não se perde");
        page.Field("Buscar música ou artista").Closest($"[{Summary}]").Should().BeNull();
        page.All("[role='switch']").Should().ContainSingle().Which.Closest($"[{Summary}]").Should().BeNull();
        SummaryOf(page).Should().Be(SummaryOf(fragment), "a página desenha o mesmo trecho");
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:UT-02")]
    public void A_linha_do_leitor_de_tela_ja_vem_na_pagina_vazia_e_fora_do_trecho()
    {
        var page = DrawSearch(Night.Quiet, "wando", error: null, SongsUpTo(3));

        page.All("[role='status']").Should().Contain(
            line => line.TextContent.Trim().Length == 0 && line.Closest("[hidden]") == null && line.Closest($"[{Summary}]") == null,
            "o leitor de tela só anuncia o que entra num status que ele já conhece");
    }

    private static MediaItem[] SongsUpTo(int count) => [.. Enumerable.Range(1, count).Select(number => Night.Song($"Música {number}"))];

    private static string? SummaryOf(GuestScreen screen) =>
        screen.All($"[{Summary}]").Should().ContainSingle("o trecho traz o texto do leitor de tela em {0}", Summary).Subject.GetAttribute(Summary);
}
