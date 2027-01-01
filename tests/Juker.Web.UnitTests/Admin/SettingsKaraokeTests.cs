using AwesomeAssertions;
using Bunit;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Admin;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>A caixa "Modo karaokê" da página "Ajustes" (SPEC-0055, seção 6).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0055:UT-03")]
public sealed class SettingsKaraokeTests : AdminTestContext
{
    private const string Label = "Modo karaokê";
    private const string Help = "Desmarcado, as versões karaokê somem da busca e ninguém consegue pedir.";

    private static readonly VenueInfo Rock = new(new VenueId(Guid.Empty), "rock", "Bar do Rock");
    private static readonly VenueRules Rules = new() { ComandaMin = 1, ComandaMax = 300 };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_caixa_diz_se_o_bar_tem_karaoke_com_o_rotulo_e_a_ajuda_ligados_a_ela(bool karaoke)
    {
        var panel = Draw(Rules with { Karaoke = karaoke });

        var box = panel.All("input[name=karaoke]").Should().ContainSingle("a página tem a caixa").Subject;
        (box.GetAttribute("type"), box.GetAttribute("value")).Should().Be(("checkbox", "1"));
        box.HasAttribute("checked").Should().Be(karaoke);

        // O rótulo é só o nome: a ajuda, dentro dele, seria lida duas vezes
        var label = panel.All("label").Should()
            .ContainSingle(label => string.Equals(Panel.TextOf(label), Label, StringComparison.Ordinal), "há uma caixa {0}", Label).Subject;
        (label.Contains(box) || (box.Id is { Length: > 0 } id && string.Equals(label.GetAttribute("for"), id, StringComparison.Ordinal)))
            .Should().BeTrue("tocar no rótulo marca a caixa");
        var help = panel.All("[id]").Should()
            .ContainSingle(text => string.Equals(text.Id, box.GetAttribute("aria-describedby"), StringComparison.Ordinal), "a caixa cita a ajuda").Subject;
        Panel.TextOf(help).Should().Be(Help);

        // E vai com as outras regras, depois das buscas no YouTube e antes dos gêneros (SPEC-0057)
        var form = box.Closest("form");
        form.Should().NotBeNull();
        form.GetAttribute("action").Should().Be("/admin/ajustes");
        form.QuerySelectorAll("input[name]").Select(input => input.GetAttribute("name")).SkipWhile(name => name is not "buscas")
            .Should().Equal(["buscas", "karaoke", .. Enumerable.Repeat("genero", 14), "qualquerGenero"]);
    }

    [Fact]
    public void Ligar_ou_desligar_troca_o_resumo_do_que_a_pagina_mostrou()
    {
        var on = SeenIn(Draw(Rules with { Karaoke = true }));
        var off = SeenIn(Draw(Rules with { Karaoke = false }));

        on.Should().NotBeEmpty();
        off.Should().NotBe(on, "quem salva por cima da mudança de outra pessoa recebe o aviso da SPEC-0050");
    }

    private static string SeenIn(Panel panel) =>
        panel.All("input[name=visto]").Should().ContainSingle().Subject.GetAttribute("value") ?? "";

    private Panel Draw(VenueRules rules) => Panel.Of(Render<SettingsPage>(parameters => parameters.Add(
        page => page.Model, new SettingsModel { Form = SettingsForm.Of(Rock, rules), Banned = [], TvConnected = false })));
}
