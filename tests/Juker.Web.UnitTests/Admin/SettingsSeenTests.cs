using AwesomeAssertions;
using Bunit;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Admin;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace Juker.Web.UnitTests.Admin;

/// <summary>O campo escondido <c>visto</c> da página "Ajustes": o resumo das oito regras que ela mostrou (SPEC-0050, seção 3).</summary>
[Trait("Category", "Unit")]
[Trait("Spec", "SPEC-0050:UT-01")]
public sealed class SettingsSeenTests : AdminTestContext
{
    private static readonly VenueInfo Rock = new(new VenueId(Guid.Empty), "rock", "Bar do Rock");
    private static readonly VenueRules Rules = new() { ComandaMin = 1, ComandaMax = 300 };

    [Fact]
    public void A_pagina_leva_escondido_o_resumo_das_regras_que_mostrou()
    {
        var seen = SeenIn(Rock, Rules);

        seen.Should().MatchRegex("^[0-9a-fA-F]{64}$", "é um SHA-256 em hexadecimal");
        SeenIn(Rock, Rules).Should().Be(seen, "as mesmas regras dão o mesmo resumo");
    }

    [Fact]
    public void Trocar_qualquer_uma_das_oito_regras_troca_o_resumo()
    {
        string[] all =
        [
            SeenIn(Rock, Rules),
            SeenIn(Rock with { Name = "Bar do Roque" }, Rules),
            SeenIn(Rock, Rules with { ComandaMin = 2 }),
            SeenIn(Rock, Rules with { ComandaMax = 301 }),
            SeenIn(Rock, Rules with { MaxPendingPerComanda = 4 }),
            SeenIn(Rock, Rules with { MaxVideoDuration = TimeSpan.FromMinutes(11) }),
            SeenIn(Rock, Rules with { RepeatWindow = TimeSpan.FromMinutes(61) }),
            SeenIn(Rock, Rules with { VotesToRemove = 6 }),
            SeenIn(Rock, Rules with { ExternalSearchesPerComanda = 6 }),
        ];

        all.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Numeros_vizinhos_que_juntos_dao_o_mesmo_texto_nao_se_confundem() =>
        SeenIn(Rock, Rules with { VotesToRemove = 1, ExternalSearchesPerComanda = 11 })
            .Should().NotBe(SeenIn(Rock, Rules with { VotesToRemove = 11, ExternalSearchesPerComanda = 1 }));

    [Fact]
    public async Task Com_erro_de_campo_ele_continua_sendo_o_que_veio_no_formulario()
    {
        // Dado o formulário de uma página aberta antes, com um campo errado
        const string Sent = "3f0c9a51d2";
        var http = new DefaultHttpContext();
        http.Request.Form = new FormCollection(new Dictionary<string, StringValues>(StringComparer.Ordinal)
        {
            ["nome"] = "Bar do Rock",
            ["porComanda"] = "abc",
            ["visto"] = Sent,
        });
        var form = await SettingsForm.BindAsync(http);

        // Quando a página volta com o erro
        var panel = Draw(form, errors: new(StringComparer.Ordinal)
        {
            [nameof(VenueSettings.MaxPendingPerComanda)] = ["Use um número de 1 a 10."],
        });

        SeenIn(panel).Should().Be(Sent);
    }

    private string SeenIn(VenueInfo venue, VenueRules rules) => SeenIn(Draw(SettingsForm.Of(venue, rules)));

    // O valor do campo, que vai no mesmo formulário das regras.
    private static string SeenIn(Panel panel)
    {
        var field = panel.All("form[action='/admin/ajustes'] input[name=visto]").Should().ContainSingle("a página leva o que mostrou").Subject;
        field.GetAttribute("type").Should().Be("hidden");
        return field.GetAttribute("value") ?? "";
    }

    private Panel Draw(SettingsForm form, Dictionary<string, string[]>? errors = null) =>
        Panel.Of(Render<SettingsPage>(parameters => parameters.Add(
            page => page.Model, new SettingsModel { Form = form, Banned = [], TvConnected = false, Errors = errors ?? [] })));
}
