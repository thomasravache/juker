using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>A linha "Este bar toca" da tela Buscar, no bar que escolheu gêneros (SPEC-0057, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0057:UT-02")]
public sealed class VenueGenresTests : GuestTestContext
{
    private const string Start = "Este bar toca";
    private const string Line = "Este bar toca: Rock · Blues e jazz";
    private const string SearchField = "Buscar música ou artista";

    [Theory]
    [InlineData(null)]
    [InlineData("evidencias")]
    public void O_bar_diz_os_generos_dele_embaixo_do_campo_e_fora_da_parte_que_muda_ao_digitar(string? query)
    {
        var song = Night.Song("Evidências");
        var model = Night.Quiet.WithGenres(Genres.BluesJazz | Genres.Rock);

        var screen = DrawSearchIn(karaoke: false, model, query, searchesLeft: null, song);

        // Entre o campo e as músicas, uma vez só e na ordem da lista
        screen.ShownOf([SearchField, Line, song.Title]).Should().Equal(SearchField, Line, song.Title);
        screen.Text.Split(Start).Should().HaveCount(2, "a linha aparece uma vez");

        // O js/guest/search.js troca só o trecho: digitar não tira a linha nem a repete
        screen.All("[data-resumo]").Should().ContainSingle().Which.TextContent.Should().NotContain(Start);
        DrawSearchFragment(model, query, searchesLeft: null, karaoke: false, song).Html.Should().NotContain(Start);
    }

    [Fact]
    public void Com_um_genero_a_linha_tem_so_ele_e_no_bar_que_toca_de_tudo_ela_nao_existe()
    {
        DrawSearchIn(karaoke: false, Night.Quiet.WithGenres(Genres.Samba), query: null, searchesLeft: 4)
            .Text.Should().Contain("Este bar toca: Samba e pagode").And.NotContain("·");

        DrawSearchIn(karaoke: false, Night.Quiet, query: null, searchesLeft: 4).Text.Should().NotContain(Start);
    }
}
