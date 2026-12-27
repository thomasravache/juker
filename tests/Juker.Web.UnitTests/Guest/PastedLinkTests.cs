using AngleSharp.Dom;
using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Web.Guest;
using Xunit;

namespace Juker.Web.UnitTests.Guest;

/// <summary>O campo do link, no fim da tela Buscar (SPEC-0046, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class PastedLinkTests : GuestTestContext
{
    private const string Label = "Colar link do YouTube";
    private const string Send = "Pedir pelo link";
    private const string Search = "Não achou? Procurar no YouTube";

    [Theory]
    [InlineData(null, false, 5)]
    [InlineData(null, true, 5)]
    [InlineData("Boate Azul", false, 5)]
    [InlineData("Boate Azul", true, 5)]
    [InlineData("Boate Azul", false, 0)]
    [Trait("Spec", "SPEC-0046:UT-02")]
    public void Com_o_bar_ligado_o_campo_e_o_botao_ficam_no_fim_da_tela(string? query, bool karaoke, int searchesLeft)
    {
        var screen = DrawSearchIn(karaoke, Night.Quiet, query, searchesLeft, Night.Song("Evidências", kind: MediaKind.Karaoke));

        // O campo está vazio, sem erro, e o botão o envia uma vez só
        var field = screen.Field(Label);
        field.GetAttribute("name").Should().Be("link");
        (field.GetAttribute("value") ?? "").Should().BeEmpty();
        field.HasAttribute("aria-invalid").Should().BeFalse();
        screen.DescriptionOf(field).Should().BeEmpty();
        var button = screen.Button(Send);
        button.HasAttribute("data-once").Should().BeTrue();
        var (action, fields) = GuestScreen.SendingOf(button);
        action.Should().Be("/b/rock/link");
        fields.Should().ContainKey("link");
        button.Closest("form").Should().Be(field.Closest("form"));

        // E os dois vêm depois da lista e da busca no YouTube, que só aparece com texto
        string[] order = query is null ? ["Artista de Evidências", Label, Send] : ["Artista de Evidências", "buscas nesta noite.", Label, Send];
        screen.ShownOf(["Artista de Evidências", "buscas nesta noite.", Label, Send]).Should().Equal(order);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Boate Azul")]
    [Trait("Spec", "SPEC-0046:UT-02")]
    public void Com_o_bar_desligado_ou_a_comanda_bloqueada_nao_ha_campo(string? query)
    {
        // O mesmo teste acha o campo quando ele existe
        HasLink(DrawSearchOutside(Night.Quiet, query, searchesLeft: 5)).Should().BeTrue();

        HasLink(DrawSearchOutside(Night.Quiet, query, searchesLeft: null)).Should().BeFalse();
        HasLink(DrawSearchOutside(Night.Quiet.Blocked(), query, searchesLeft: 5)).Should().BeFalse();
        HasLink(DrawSearchOutside(Night.Quiet.Blocked(), query, searchesLeft: null)).Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:UT-02")]
    public void O_botao_do_link_nao_se_confunde_com_o_Pedir_da_musica()
    {
        var screen = DrawSearchOutside(Night.Quiet, "Boate Azul", searchesLeft: 5, Night.Song("Evidências"));

        screen.Buttons.Where(button => button is "Pedir" or Send or Search).Should().Equal("Pedir", Search, Send);
    }

    private static bool HasLink(GuestScreen screen)
    {
        var isShown = screen.Buttons.Contains(Send, StringComparer.Ordinal);
        screen.Text.Contains(Label, StringComparison.Ordinal).Should().Be(isShown);
        screen.All("input[name='link'], form[action$='/link']").Any().Should().Be(isShown);
        return isShown;
    }
}
