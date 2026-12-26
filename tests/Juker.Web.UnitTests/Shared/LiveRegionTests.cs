using AngleSharp.Dom;
using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

[Trait("Category", "Unit")]
public sealed class LiveRegionTests : BunitContext
{
    private const string Offline = "Sem conexão. Tentando de novo…";

    [Theory]
    [InlineData("/x/trecho")]
    [InlineData("/x/trecho?novo=1")]
    [Trait("Spec", "SPEC-0048:UT-01")]
    public void Traz_o_conteudo_o_endereco_o_intervalo_e_o_aviso_escondido(string url)
    {
        var region = RenderRegion(url, everySeconds: 37);

        // Então o endereço e o intervalo estão no mesmo elemento, à volta do conteúdo
        var content = region.Find("#conteudo");
        content.TextContent.Should().Be("Evidências");
        var live = content.Ancestors<IElement>().Should()
            .ContainSingle(element => ValuesOf(element).Contains(url), "o endereço do trecho vai num atributo").Subject;
        ValuesOf(live).Should().Contain(value => value == "37" || value == "37000");

        // E o aviso já veio, escondido, num papel de status só
        var notice = region.FindAll("[role='status']").Should().ContainSingle().Subject;
        notice.TextContent.Trim().Should().Be(Offline);
        HiddenAround(notice).Should().NotBeNull("sem queda, o aviso não aparece");
        HiddenAround(content).Should().BeNull("o conteúdo aparece");

        // E fora do que é trocado, que é o que está em volta do conteúdo
        content.ParentElement!.Contains(notice).Should().BeFalse("a troca apagaria o aviso");
    }

    [Theory]
    [InlineData("/x")]
    [InlineData("/x?y=/trecho")]
    [InlineData("/x-trecho")]
    [Trait("Spec", "SPEC-0048:UT-01")]
    public void Caminho_sem_trecho_no_fim_da_erro_ao_desenhar(string url)
    {
        // Dado que o endereço certo desenha
        RenderRegion("/x/trecho", everySeconds: 4).Find("#conteudo").TextContent.Should().Be("Evidências");

        var render = () => RenderRegion(url, everySeconds: 4);

        render.Should().Throw<Exception>();
    }

    private IRenderedComponent<LiveRegion> RenderRegion(string url, int everySeconds) => Render<LiveRegion>(parameters => parameters
        .Add(region => region.Url, url)
        .Add(region => region.EverySeconds, everySeconds)
        .AddChildContent("<p id=\"conteudo\">Evidências</p>"));

    private static IEnumerable<string> ValuesOf(IElement element) => element.Attributes.Select(attribute => attribute.Value);

    private static IElement? HiddenAround(IElement element) => element.Closest("[hidden]");
}
