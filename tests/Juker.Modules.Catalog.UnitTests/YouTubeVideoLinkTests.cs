using AwesomeAssertions;
using Juker.Modules.Catalog.Infrastructure.YouTube;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

/// <summary>Os links que o cliente pode colar (SPEC-0046, seção 6).</summary>
[Trait("Category", "Unit")]
public sealed class YouTubeVideoLinkTests
{
    private const string Code = "abcDEF123_-";
    private const int MaxLength = 500;

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("http://www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("https://youtube.com/watch?v=abcDEF123_-")]
    [InlineData("http://youtube.com/watch?v=abcDEF123_-")]
    [InlineData("youtube.com/watch?v=abcDEF123_-")]
    [InlineData("https://www.youtube.com/watch?list=PL1&v=abcDEF123_-&t=42s")]
    [InlineData("https://m.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("m.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("https://music.youtube.com/watch?v=abcDEF123_-&si=x")]
    [InlineData("https://youtu.be/abcDEF123_-?si=x")]
    [InlineData("https://youtu.be/abcDEF123_-")]
    [InlineData("youtu.be/abcDEF123_-")]
    [InlineData("https://www.youtube.com/shorts/abcDEF123_-/")]
    [InlineData("https://www.youtube.com/shorts/abcDEF123_-")]
    [InlineData("  HTTPS://WWW.YOUTUBE.COM/watch?v=abcDEF123_-  ")]
    [Trait("Spec", "SPEC-0046:UT-01")]
    public void Link_de_video_do_YouTube_da_o_codigo(string link) => YouTubeVideoLink.ReadId(link).Should().Be(Code);

    [Theory]
    [InlineData("https://www.youtube.com/playlist?list=PL1")]
    [InlineData("https://www.youtube.com/@canal")]
    [InlineData("https://www.youtube.com/channel/UC1")]
    [InlineData("https://www.youtube.com/results?search_query=x")]
    [InlineData("https://www.youtube.com/live/abcDEF123_-")]
    [InlineData("https://www.youtube.com/embed/abcDEF123_-")]
    [InlineData("https://www.youtube.com/watch")]
    [InlineData("https://www.youtube.com/watch?list=abcDEF123_-")]
    [InlineData("https://www.youtube.com/watch?vv=abcDEF123_-")]
    [InlineData("https://www.youtube.com/watch#v=abcDEF123_-")]
    [InlineData("https://www.youtube.com/canal/watch?v=abcDEF123_-")]
    [InlineData("https://www.youtube.com/")]
    [Trait("Spec", "SPEC-0046:UT-01")]
    public void Endereco_do_YouTube_que_nao_e_de_video_nao_vale(string link) => YouTubeVideoLink.ReadId(link).Should().BeNull();

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_-x")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_é")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_.")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF,123_")]
    [InlineData("https://youtu.be/")]
    [InlineData("https://youtu.be/abcDEF123_")]
    [InlineData("https://youtu.be/abcDEF123_-x")]
    [InlineData("https://www.youtube.com/shorts/abcDEF123_")]
    [InlineData("https://www.youtube.com/shorts/abcDEF123_-x")]
    [InlineData("abcDEF123_-")]
    [InlineData("olha essa https://youtu.be/abcDEF123_-")]
    [InlineData("https://youtu.be/abcDEF123_- olha essa")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_- olha essa")]
    [InlineData("https://youtu.be/abcDEF123_- https://youtu.be/outroVIDEO1")]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Spec", "SPEC-0046:UT-01")]
    public void Codigo_errado_sozinho_ou_com_texto_junto_nao_vale(string link) => YouTubeVideoLink.ReadId(link).Should().BeNull();

    [Theory]
    [InlineData("https://youtube.com.evil.com/watch?v=abcDEF123_-")]
    [InlineData("https://www.youtube.com@evil.com/watch?v=abcDEF123_-")]
    [InlineData("https://evil.com/youtu.be/abcDEF123_-")]
    [InlineData("https://youtu.be.evil.com/abcDEF123_-")]
    [InlineData("https://youtu.be@evil.com/abcDEF123_-")]
    [InlineData("https://evil.com/?u=https://youtu.be/abcDEF123_-")]
    [InlineData("https://evil.com#@www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("https://fakeyoutube.com/watch?v=abcDEF123_-")]
    [InlineData("https://gaming.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("https://wwwxyoutube.com/watch?v=abcDEF123_-")]
    [InlineData("https://www.youtube-nocookie.com/embed/abcDEF123_-")]
    [InlineData("https://www.youtube-nocookie.com/watch?v=abcDEF123_-")]
    [InlineData("https://www.youtube.com:8080/watch?v=abcDEF123_-")]
    [InlineData("https://youtu.be:8080/abcDEF123_-")]
    [InlineData("ftp://www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("javascript:alert(1)")]
    [InlineData("javascript://www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("http://169.254.169.254/")]
    [InlineData("http://169.254.169.254/watch?v=abcDEF123_-")]
    [InlineData("http://localhost/watch?v=abcDEF123_-")]
    [InlineData("https://vimeo.com/1")]
    [Trait("Spec", "SPEC-0046:UT-01")]
    public void Outro_site_porta_ou_protocolo_nao_vale(string link) => YouTubeVideoLink.ReadId(link).Should().BeNull();

    [Fact]
    [Trait("Spec", "SPEC-0046:UT-01")]
    public void Caractere_nulo_dentro_do_link_nao_vale()
    {
        YouTubeVideoLink.ReadId("https://youtu.be/abcDEF\0123_-").Should().BeNull();
        YouTubeVideoLink.ReadId("https://youtu.be/abcDEF123_-\0olha essa").Should().BeNull();
        YouTubeVideoLink.ReadId("https://www.you\0tube.com/watch?v=abcDEF123_-").Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:UT-01")]
    public void Link_vale_ate_500_caracteres()
    {
        const string Start = $"https://www.youtube.com/watch?v={Code}&x=";

        YouTubeVideoLink.ReadId(Start.PadRight(MaxLength, 'a')).Should().Be(Code);
        YouTubeVideoLink.ReadId(Start.PadRight(MaxLength + 1, 'a')).Should().BeNull();
        YouTubeVideoLink.ReadId(Start.PadRight(100_000, 'a')).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:UT-01")]
    public void Com_o_v_repetido_sai_no_maximo_um_dos_codigos()
    {
        // A spec não diz qual dos dois vale: o que não pode é sair outra coisa, como os dois juntos
        YouTubeVideoLink.ReadId($"https://www.youtube.com/watch?v={Code}&v=outroVIDEO1").Should().BeOneOf(null, Code, "outroVIDEO1");
    }
}
