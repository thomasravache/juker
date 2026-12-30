using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Js;

/// <summary>O que o celular decide enquanto a pessoa digita em Buscar (SPEC-0054, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class SearchScriptTests
{
    private const string Suggestions = "";
    private const int Ok = 200;
    private const int Redirect = 0;

    [Theory]
    [InlineData("evid", "evid ")]
    [InlineData("evid", "  evid")]
    [InlineData("evid", "evid")]
    [InlineData(Suggestions, "")]
    [InlineData(Suggestions, "   ")]
    [Trait("Spec", "SPEC-0054:UT-01")]
    public void Texto_igual_ao_da_tela_nao_pergunta(string shown, string typed) =>
        SearchScript.Load().TextToAsk(shown, typed).Should().BeNull();

    [Theory]
    [InlineData("evid", "evide", "evide")]
    [InlineData("evid", " evi ", "evi")]
    [InlineData("evid", "ev", "ev")]
    [InlineData("evid", "evid x", "evid x")]
    [InlineData(Suggestions, "evid", "evid")]
    [Trait("Spec", "SPEC-0054:UT-01")]
    public void Texto_que_mudou_pergunta_sem_os_espacos_das_pontas(string shown, string typed, string expected) =>
        SearchScript.Load().TextToAsk(shown, typed).Should().Be(expected);

    [Theory]
    [InlineData("e")]
    [InlineData(" e ")]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Spec", "SPEC-0054:UT-01")]
    public void Com_menos_de_dois_caracteres_a_pergunta_e_a_das_sugestoes(string typed) =>
        SearchScript.Load().TextToAsk("evid", typed).Should().Be(Suggestions);

    [Theory]
    [InlineData("evidencias", "evidencias")]
    [InlineData("evidencias", " evidencias ")]
    [InlineData(Suggestions, "")]
    [InlineData(Suggestions, "e")]
    [Trait("Spec", "SPEC-0054:UT-01")]
    public void A_resposta_do_ultimo_texto_entra(string asked, string typed) =>
        SearchScript.Load().NextStep(asked, typed, Ok).Should().Be("swap");

    [Theory]
    [InlineData("evi", "evidencias")]
    [InlineData("evidencias", "evi")]
    [InlineData("evi", "")]
    [InlineData(Suggestions, "evi")]
    [Trait("Spec", "SPEC-0054:UT-01")]
    public void A_resposta_de_um_texto_antigo_e_descartada(string asked, string typed)
    {
        var script = SearchScript.Load();

        script.NextStep(asked, typed, Ok).Should().Be("drop");
        script.NextStep(asked, typed, Ok, busy: true).Should().Be("drop");

        // E a que foi cancelada pela pergunta seguinte não é falta de conexão
        script.NextStep(asked, typed, status: null).Should().Be("drop");
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:UT-01")]
    public void Com_um_botao_da_lista_sendo_tocado_a_resposta_espera_ele_ser_solto()
    {
        var script = SearchScript.Load();

        // Quando a resposta chega com o dedo em "Pedir", então a lista não muda
        script.NextStep("evidencias", "evidencias", Ok, busy: true).Should().Be("hold");

        // E, com ele solto, ela entra, se o texto ainda é o mesmo
        script.NextStep("evidencias", "evidencias", Ok).Should().Be("swap");
        script.NextStep("evidencias", "boate", Ok).Should().Be("drop");
    }

    [Theory]
    [InlineData(Redirect)]
    [InlineData(401)]
    [Trait("Spec", "SPEC-0054:UT-01")]
    public void Redirecionamento_e_401_abrem_a_pagina(int status)
    {
        var script = SearchScript.Load();

        script.NextStep("evidencias", "evidencias", status).Should().Be("open");
        script.NextStep(Suggestions, "", status).Should().Be("open");
    }

    [Theory]
    [InlineData(400)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(502)]
    [InlineData(503)]
    [InlineData(null)]
    [Trait("Spec", "SPEC-0054:UT-01")]
    public void Qualquer_outra_falha_mostra_o_aviso_na_primeira_vez(int? status) =>
        SearchScript.Load().NextStep("evidencias", "evidencias", status).Should().Be("warn");
}
