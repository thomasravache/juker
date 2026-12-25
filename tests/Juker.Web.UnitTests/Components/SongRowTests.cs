using System.Text.RegularExpressions;
using AwesomeAssertions;
using Bunit;
using Juker.Web.Components;
using Xunit;

namespace Juker.Web.UnitTests.Components;

[Trait("Category", "Unit")]
public sealed partial class SongRowTests : BunitContext
{
    private const string Script = "<script>alert(1)</script>";
    private const string Thumbnail = "https://i.ytimg.com/vi/dQw4w9WgXcQ/mqdefault.jpg";

    private static readonly TimeSpan Duration = new(0, 4, 38);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0007:UT-03")]
    public void Titulo_e_artista_de_fora_saem_como_texto(bool withThumbnail)
    {
        var row = RenderRow(Script, "<b>Banda</b>", Duration, withThumbnail);

        row.FindAll("script, b").Should().BeEmpty();
        TextOf(row).Should().Contain(Script).And.Contain("<b>Banda</b>").And.Contain("2ª");
    }

    [Theory]
    [InlineData(0, 0, 7, "0:07")]
    [InlineData(0, 4, 38, "4:38")]
    [InlineData(1, 2, 5, "1:02:05")]
    [Trait("Spec", "SPEC-0007:UT-03")]
    public void Duracao_sai_em_minutos_e_so_ganha_a_hora_quando_passa_dela(int hours, int minutes, int seconds, string expected)
    {
        var row = RenderRow("Evidências", "Chitãozinho", new TimeSpan(hours, minutes, seconds), withThumbnail: true);

        Clock().Matches(TextOf(row)).Select(match => match.Value).Should().Equal(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-03")]
    public void Com_miniatura_a_imagem_tem_tamanho_fixo_e_espera_aparecer_na_tela()
    {
        var image = RenderRow("Evidências", "Chitãozinho", Duration, withThumbnail: true).Find("img");

        image.GetAttribute("src").Should().Be(Thumbnail);
        image.GetAttribute("width").Should().Be("96");
        image.GetAttribute("height").Should().Be("54");
        image.GetAttribute("loading").Should().Be("lazy");
        image.GetAttribute("alt").Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-03")]
    public void Sem_miniatura_entra_o_icone_de_musica()
    {
        var music = Render<Icon>(parameters => parameters.Add(icon => icon.Name, "music")).Find("svg").InnerHtml.Trim();
        var row = RenderRow("Evidências", "Chitãozinho", Duration, withThumbnail: false);

        row.FindAll("img").Should().BeEmpty();
        row.FindAll("svg").Select(svg => svg.InnerHtml.Trim()).Should().Equal(music);
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-03")]
    public void Sem_posicao_nao_sai_numero_de_ordem_e_o_conteudo_aparece()
    {
        var row = Render<SongRow>(parameters => parameters
            .Add(row => row.Title, "Evidências")
            .Add(row => row.Artist, "Chitãozinho")
            .Add(row => row.Duration, Duration)
            .AddChildContent("<button>Pedir</button>"));

        TextOf(row).Should().NotContain("ª");
        row.Find("button").TextContent.Should().Be("Pedir");
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:UT-03")]
    public void Highlight_muda_a_cara_da_linha() =>
        RenderRow("Evidências", "Chitãozinho", Duration, withThumbnail: true, highlight: true).Markup
            .Should().NotBe(RenderRow("Evidências", "Chitãozinho", Duration, withThumbnail: true).Markup);

    private IRenderedComponent<SongRow> RenderRow(
        string title, string artist, TimeSpan duration, bool withThumbnail, bool highlight = false) =>
        Render<SongRow>(parameters => parameters
            .Add(row => row.Title, title)
            .Add(row => row.Artist, artist)
            .Add(row => row.Thumbnail, withThumbnail ? new Uri(Thumbnail) : null)
            .Add(row => row.Duration, duration)
            .Add(row => row.Position, 2)
            .Add(row => row.Highlight, highlight));

    private static string TextOf(IRenderedComponent<SongRow> row) =>
        string.Concat(row.Nodes.Select(node => node.TextContent));

    [GeneratedRegex(@"\d+(?::\d+)+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Clock();
}
