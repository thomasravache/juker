using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>O fim da tela Buscar, que leva à busca no YouTube (SPEC-0014, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class ExternalSearchTests : GuestTestContext
{
    private const string Search = "Não achou? Procurar no YouTube";
    private const string LeftText = "buscas nesta noite";

    [Theory]
    [InlineData(5, 5, "Restam 5 de 5 buscas nesta noite.")]
    [InlineData(4, 5, "Restam 4 de 5 buscas nesta noite.")]
    [InlineData(1, 5, "Resta 1 de 5 buscas nesta noite.")]
    [InlineData(0, 5, "Restam 0 de 5 buscas nesta noite.")]
    [InlineData(2, 3, "Restam 2 de 3 buscas nesta noite.")]
    [Trait("Spec", "SPEC-0014:UT-04")]
    public void Com_texto_pesquisado_o_fim_da_tela_tem_o_botao_e_quantas_buscas_restam(int left, int limit, string expected)
    {
        var model = Night.Quiet with { Rules = Night.Quiet.Rules with { ExternalSearchesPerComanda = limit } };

        // Quando a busca achou uma música e quando não achou nada
        foreach (var songs in new MediaItem[][] { [Night.Song("Evidências")], [] })
        {
            var screen = DrawSearchOutside(model, "Boate Azul", left, songs);

            // Então o botão leva o texto, uma vez só, e a conta aparece
            var button = screen.Button(Search);
            button.HasAttribute("data-once").Should().BeTrue();
            var (action, fields) = GuestScreen.SendingOf(button);
            action.Should().Be("/b/rock/youtube");
            fields.Should().Equal(new Dictionary<string, string>(StringComparer.Ordinal) { ["q"] = "Boate Azul" });
            screen.Text.Should().Contain(expected);

            // E os dois ficam depois do que o catálogo achou
            var result = songs.Length > 0 ? "Evidências" : "Não achamos “Boate Azul”";
            screen.ShownOf([Search, result]).Should().Equal(result, Search);
        }
    }

    [Theory]
    [InlineData(null, 4, false)]
    [InlineData("Boate Azul", null, false)]
    [InlineData("Boate Azul", 4, true)]
    [Trait("Spec", "SPEC-0014:UT-04")]
    public void Sem_texto_com_o_bar_desligado_ou_com_a_comanda_bloqueada_nao_ha_nada(string? query, int? left, bool isBlocked)
    {
        GuestModel model = isBlocked ? Night.Quiet.Blocked() : Night.Quiet;

        var screen = DrawSearchOutside(model, query, left, Night.Song("Evidências"));

        screen.Songs().Should().ContainSingle();
        screen.Buttons.Should().NotContain(Search);
        screen.Text.Should().NotContain(LeftText);
        screen.Html.Should().NotContain("/b/rock/youtube");
    }
}
