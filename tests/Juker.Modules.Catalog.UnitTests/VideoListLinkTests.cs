using AwesomeAssertions;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Xunit;

namespace Juker.Modules.Catalog.UnitTests;

[Trait("Category", "Unit")]
public sealed class VideoListLinkTests
{
    [Theory]
    [InlineData("https://www.youtube.com/playlist?list=PLjukerTESTE01")]
    [InlineData("youtube.com/watch?v=abcDEF123_-&list=PLjukerTESTE01")]
    [InlineData("https://youtu.be/abcDEF123_-?list=PLjukerTESTE01")]
    [InlineData("https://www.youtube.com/watch?list=PLjukerTESTE01&v=abcDEF123_-")]
    [InlineData("https://www.youtube.com/playlist?si=x&list=PLjukerTESTE01&index=2")]
    [InlineData("https://music.youtube.com/playlist?list=PLjukerTESTE01")]
    [InlineData("HTTPS://WWW.YouTube.com/playlist?list=PLjukerTESTE01")]
    [Trait("Spec", "SPEC-0016:UT-01")]
    public void Link_com_playlist_da_a_playlist(string text) =>
        VideoListLink.Read(text).Should().Be(new VideoList(VideoListKind.Playlist, "PLjukerTESTE01"));

    [Fact]
    [Trait("Spec", "SPEC-0016:UT-01")]
    public void Codigo_da_playlist_pode_ter_sublinhado_e_hifen() =>
        VideoListLink.Read("https://www.youtube.com/playlist?list=PL_juker-01")
            .Should().Be(new VideoList(VideoListKind.Playlist, "PL_juker-01"));

    [Theory]
    [InlineData("https://www.youtube.com/channel/UCjukerTESTE02")]
    [InlineData("https://www.youtube.com/channel/UCjukerTESTE02/videos")]
    [InlineData("m.youtube.com/channel/UCjukerTESTE02")]
    [Trait("Spec", "SPEC-0016:UT-01")]
    public void Link_do_canal_da_o_codigo_dele(string text) =>
        VideoListLink.Read(text).Should().Be(new VideoList(VideoListKind.ChannelById, "UCjukerTESTE02"));

    [Theory]
    [InlineData("@jukerteste")]
    [InlineData("https://www.youtube.com/@jukerteste")]
    [InlineData("http://m.youtube.com/@jukerteste/videos?x=1")]
    [Trait("Spec", "SPEC-0016:UT-01")]
    public void Nome_do_canal_sozinho_ou_no_link_da_o_nome_com_arroba(string text) =>
        VideoListLink.Read(text).Should().Be(new VideoList(VideoListKind.ChannelByName, "@jukerteste"));

    // No link copiado do navegador, a letra com acento vem codificada.
    [Theory]
    [InlineData("@joão")]
    [InlineData("https://www.youtube.com/@joão")]
    [InlineData("https://www.youtube.com/@jo%C3%A3o")]
    [Trait("Spec", "SPEC-0016:UT-01")]
    public void Nome_do_canal_com_acento_e_o_mesmo_no_link_codificado(string text) =>
        VideoListLink.Read(text).Should().Be(new VideoList(VideoListKind.ChannelByName, "@joão"));

    [Theory]
    [InlineData("")]
    [InlineData("PLjukerTESTE01")]
    [InlineData("UCjukerTESTE02")]
    [InlineData("jukerteste")]
    [InlineData("@")]
    [InlineData("https://www.youtube.com/@")]
    [InlineData("https://www.youtube.com/c/jukerteste")]
    [InlineData("https://www.youtube.com/user/jukerteste")]
    [InlineData("https://www.youtube.com/jukerteste")]
    [InlineData("https://www.youtube.com/watch?v=abcDEF123_-")]
    [InlineData("https://youtu.be/abcDEF123_-")]
    [InlineData("https://www.youtube.com/playlist")]
    [InlineData("https://www.youtube.com/playlist?list=")]
    [InlineData("https://www.youtube.com/playlist?xlist=PLjukerTESTE01")]
    [InlineData("https://www.youtube.com/playlist?list=PLjuker%26key")]
    [InlineData("https://www.youtube.com/playlist?list=PLjukerTESTE01é")]
    [InlineData("https://www.youtube.com/channel/")]
    [InlineData("https://www.youtube.com/channel/UCjukerTESTE02é")]
    [InlineData("https://vimeo.com/1")]
    [InlineData("https://vimeo.com/playlist?list=PLjukerTESTE01")]
    [InlineData("https://youtube.com.evil.com/playlist?list=PLjukerTESTE01")]
    [InlineData("https://www.youtube.com@evil.com/playlist?list=PLjukerTESTE01")]
    [InlineData("https://evil.com/www.youtube.com/playlist?list=PLjukerTESTE01")]
    [InlineData("https://fakeyoutube.com/playlist?list=PLjukerTESTE01")]
    [InlineData("https://youtube.com.evil.com/@jukerteste")]
    [InlineData("https://www.youtube.com@evil.com/channel/UCjukerTESTE02")]
    [InlineData("file:///etc/passwd")]
    [Trait("Spec", "SPEC-0016:UT-01")]
    public void O_que_nao_e_playlist_nem_canal_nao_da_nada(string text) =>
        VideoListLink.Read(text).Should().BeNull();
}
