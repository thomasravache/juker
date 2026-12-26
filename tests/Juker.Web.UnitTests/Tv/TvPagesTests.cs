using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AwesomeAssertions;
using Bunit;
using Juker.Web.Tv;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

/// <summary>Os textos das três páginas de <c>/tv</c>, letra por letra, no HTML que sai do servidor.</summary>
[Trait("Category", "Unit")]
public sealed partial class TvPagesTests : BunitContext
{
    // A mensagem que aparece no lugar da tela, numa situação só.
    private static readonly string[] Notices =
    [
        "O YouTube não abriu. Tentando de novo…",
        "Aperte Enter para ligar o som",
        "Sem conexão com o Juker. Tentando de novo…",
        "Pausado pelo bar",
        "O vídeo não tocou. Tentando de novo em s…",
        "O Juker está aberto em outra janela.",
    ];

    public TvPagesTests() => Services.AddSingleton(RepositoryAssets.Links());

    [Theory]
    [InlineData("Conectar esta TV")]
    [InlineData("Entre com o usuário e a senha do painel.")]
    [InlineData("Esta TV vai continuar conectada. A anterior será desligada.")]
    [InlineData("Se o navegador oferecer para salvar a senha, escolha Nunca.")]
    [Trait("Spec", "SPEC-0021:UT-01")]
    public void A_conexao_diz_o_que_vai_acontecer(string text) => ReadText(Render<TvConnectPage>()).Should().Contain(text);

    [Fact]
    [Trait("Spec", "SPEC-0021:UT-01")]
    public void A_conexao_manda_o_usuario_e_a_senha_por_um_formulario_comum()
    {
        var page = Render<TvConnectPage>();

        page.FindAll("h1").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Conectar esta TV");
        var form = page.FindAll("form").Should().ContainSingle().Subject;
        form.GetAttribute("method").Should().BeEquivalentTo("post");
        form.GetAttribute("action").Should().Be("/tv/entrar");
        FieldOf(page, "Usuário").GetAttribute("name").Should().Be("usuario");
        var password = FieldOf(page, "Senha");
        (password.GetAttribute("name"), password.GetAttribute("type")).Should().Be(("senha", "password"));
        form.QuerySelectorAll("button").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Conectar");

        // E, sem erro, não há aviso
        page.FindAll("[role='alert']").Should().BeEmpty();
        (FieldOf(page, "Usuário").GetAttribute("value") ?? "").Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:UT-01")]
    public void Depois_de_um_erro_o_usuario_fica_e_a_senha_volta_vazia()
    {
        var page = Render<TvConnectPage>(parameters => parameters
            .Add(page => page.UserName, "ana")
            .Add(page => page.Error, "Usuário ou senha inválidos."));

        page.FindAll("[role='alert']").Should().ContainSingle().Which.TextContent.Trim().Should().Be("Usuário ou senha inválidos.");
        FieldOf(page, "Usuário").GetAttribute("value").Should().Be("ana");
        (FieldOf(page, "Senha").GetAttribute("value") ?? "").Should().BeEmpty();
    }

    [Theory]
    [InlineData("juker.exemplo", "Abra juker.exemplo/tv. Pelo número, o YouTube não toca.")]
    [InlineData(null, "Abra esta página pelo endereço do Juker, não pelo número.")]
    [Trait("Spec", "SPEC-0021:UT-01")]
    public void A_pagina_do_numero_de_IP_so_diz_o_endereco_certo(string? address, string text)
    {
        var page = Render<TvAddressPage>(parameters => parameters.Add(page => page.Address, address));
        ReadText(page).Should().Be(text);
        page.FindAll("form, input, button, script").Should().BeEmpty();
    }

    // Os espaços que o screen.js preenche somem aqui: "Pedido da comanda" sem o número.
    [Theory]
    [InlineData("Vídeos do YouTube")]
    [InlineData("Tocando agora")]
    [InlineData("Clipe")]
    [InlineData("Karaokê")]
    [InlineData("Letra")]
    [InlineData("Ao vivo")]
    [InlineData("Pedido da comanda")]
    [InlineData("Playlist da casa")]
    [InlineData("A seguir")]
    [InlineData("Comanda")]
    [InlineData("Peça sua música")]
    [InlineData("Código")]
    [InlineData("Pedidos pausados")]
    [InlineData("A fila está vazia")]
    [InlineData("Aponte a câmera e peça a primeira música")]
    [InlineData("Peça o código à equipe do bar")]
    [Trait("Spec", "SPEC-0021:UT-01")]
    public void Todo_texto_da_tela_conectada_nasce_no_HTML(string text) => ReadText(Render<TvScreenPage>()).Should().Contain(text);

    [Fact]
    [Trait("Spec", "SPEC-0021:UT-01")]
    public void Os_avisos_nascem_no_HTML_e_escondidos()
    {
        var page = Render<TvScreenPage>();
        ReadText(page).Should().ContainAll(Notices);

        // Sem o que está escondido, nenhum deles sobra
        foreach (var hidden in page.FindAll("[hidden], template").ToList())
        {
            hidden.Remove();
        }

        var visible = Clean(string.Concat(page.Nodes.Select(node => node.TextContent)));
        visible.Should().Contain("Vídeos do YouTube").And.NotContainAny(Notices);
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:UT-01")]
    public void A_tela_conectada_aponta_para_o_player_sem_o_carregar()
    {
        var page = Render<TvScreenPage>();
        page.FindAll("[data-player]").Should().ContainSingle()
            .Which.GetAttribute("data-player").Should().Be($"/js/tv/youtube.{RepositoryAssets.Fingerprint}.js");
        page.FindAll("script").Should().ContainSingle().Which.GetAttribute("type").Should().Be("module");
        page.FindAll("form").Should().BeEmpty();
    }

    private static IElement FieldOf(IRenderedComponent<TvConnectPage> page, string label)
    {
        var id = page.FindAll("label").Should().ContainSingle(one => one.TextContent.Trim() == label).Subject.GetAttribute("for");
        return page.Find($"input[id='{id}']");
    }

    /// <summary>O texto do HTML inteiro, também o escondido e o de um <c>template</c>, que não faz parte da árvore da página.</summary>
    private static string ReadText<T>(IRenderedComponent<T> page)
        where T : IComponent => Clean(Tag().Replace(page.Markup, string.Empty));

    private static string Clean(string text) => Spaces().Replace(WebUtility.HtmlDecode(text), " ").Trim();

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Spaces();
}
