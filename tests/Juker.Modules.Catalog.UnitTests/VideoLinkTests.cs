using AwesomeAssertions;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class VideoLinkTests
{
    [Theory]
    [InlineData("abcDEF123_-")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("youtube.com/watch?list=PL1&v=abcDEF123_-&t=42s")]
    [InlineData("http://m.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("https://music.youtube.com/watch?v=abcDEF123_-&si=x")]
    [InlineData("https://youtu.be/abcDEF123_-?si=x")]
    [InlineData("https://www.youtube.com/shorts/abcDEF123_-")]
    [Trait("Spec", "SPEC-0015:UT-04")]
    public void Codigo_sozinho_ou_link_do_video_da_o_codigo(string text) =>
        VideoLink.ReadId(text).Should().Be("abcDEF123_-");

    [Theory]
    [InlineData("")]
    [InlineData("abcDEF123_")]
    [InlineData("abcDEF123_-x")]
    [InlineData("abcDEF123_é")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_-x")]
    [InlineData("https://youtu.be/abcDEF123_")]
    [InlineData("https://www.youtube.com/playlist?list=PL1")]
    [InlineData("https://www.youtube.com/embed/abcDEF123_-")]
    [InlineData("https://www.youtube.com/watch")]
    [InlineData("https://www.youtube.com/watch?list=abcDEF123_-")]
    [InlineData("https://www.youtube.com/watch?vv=abcDEF123_-")]
    [InlineData("https://youtube.com.evil.com/watch?v=abcDEF123_-")]
    [InlineData("https://www.youtube.com@evil.com/watch?v=abcDEF123_-")]
    [InlineData("https://evil.com/www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("https://fakeyoutube.com/watch?v=abcDEF123_-")]
    [InlineData("https://vimeo.com/1")]
    [InlineData("javascript:alert(1)")]
    [Trait("Spec", "SPEC-0015:UT-04")]
    public void O_que_nao_e_codigo_nem_link_do_video_e_invalido(string text) =>
        VideoLink.ReadId(text).Should().BeNull();
}
