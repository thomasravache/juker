using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class SheetFromChannelTests(PostgresFixture db)
{
    private const string Channel = "@jukerteste";
    private const int MostCalls = 21;
    private const int MostPages = 10;

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-02")]
    public async Task Canal_pelo_nome_e_pelo_codigo_da_a_mesma_planilha_e_para_no_limite()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        foreach (var source in new[]
        {
            Channel, "https://www.youtube.com/@jukerteste", "https://www.youtube.com/channel/UCjukerTESTE02",
        })
        {
            var before = youtube.Requests.Count;
            var (csv, summary) = await factory.WriteSheetAsync(source, "--kind", "Karaokê", "--limit", "3", "--house");

            // Dos três primeiros itens, um é repetido: saem dois, e o repetido não entra na conta
            YouTubeShortcuts.Lines(csv).Should().Equal(
                CatalogShortcuts.Header,
                "Moda Inventada;Canal do João;karaoke;https://youtu.be/videoAAAA01;4:38;sim",
                "Baião Inventado;Trio Inventado;karaoke;https://youtu.be/videoBBBB02;0:45;sim");
            summary.Should().Be("Escritas 2 músicas.");

            // E a página seguinte não é pedida
            youtube.Operations().Skip(before).Should().Equal("channels", "playlistItems", "videos");
        }

        // Nem com um item só
        var (one, oneSummary) = await factory.WriteSheetAsync(Channel, "--limit", "1");
        YouTubeShortcuts.Lines(one).Should().HaveCount(2);
        oneSummary.Should().Be("Escrita 1 música.");
    }

    [Theory]
    [InlineData("clipe", "clipe")]
    [InlineData("KARAOKE", "karaoke")]
    [InlineData("letra", "letra")]
    [InlineData("Ao-Vivo", "ao-vivo")]
    [InlineData("outro", "outro")]
    [Trait("Spec", "SPEC-0016:IT-02")]
    public async Task Tipo_e_lido_como_na_planilha(string typed, string written)
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        var (csv, _) = await factory.WriteSheetAsync(Channel, "--kind", typed, "--limit", "3");

        YouTubeShortcuts.Lines(csv).Skip(1).Should().HaveCount(2).And
            .OnlyContain(line => line.Contains($";{written};https://youtu.be/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("50", 44, new[] { "playlistItems", "videos" })]
    [InlineData("51", 44, new[] { "playlistItems", "playlistItems", "videos", "videos" })]
    [InlineData("500", 45, new[] { "playlistItems", "playlistItems", "videos", "videos" })]
    [Trait("Spec", "SPEC-0016:IT-02")]
    public async Task Limite_vale_no_fim_e_no_meio_de_uma_pagina(string limit, int written, string[] operations)
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        var (csv, _) = await factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLjukerTESTE01"), "--limit", limit);

        YouTubeShortcuts.Lines(csv).Should().HaveCount(written + 1);
        youtube.Operations().Should().BeEquivalentTo(operations);
    }

    // Com páginas que nunca acabam, nem chegar ao limite nem a falta de nextPageToken param o comando.
    [Theory]
    [InlineData("PLvolta", new[] { "videoAAAA01", "videoBBBB02" }, "Escritas 2 músicas.")]
    [InlineData("PLoca", new string[0], "Escritas 0 músicas.")]
    [Trait("Spec", "SPEC-0016:IT-02")]
    public async Task Playlist_que_da_voltas_nao_passa_de_21_chamadas(string playlist, string[] videos, string summary)
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        var sheet = await factory.WriteSheetAsync(YouTubeShortcuts.Playlist(playlist), "--limit", "500")
            .WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        youtube.Requests.Should().HaveCountGreaterThan(1).And.HaveCountLessThanOrEqualTo(MostCalls);
        youtube.Operations().Count(operation => string.Equals(operation, "playlistItems", StringComparison.Ordinal))
            .Should().BeLessThanOrEqualTo(MostPages);

        // E sai o que foi lido, cada vídeo uma vez
        YouTubeShortcuts.Lines(sheet.Csv).Skip(1).Select(line => line.Split("https://youtu.be/")[1][..11]).Should().Equal(videos);
        sheet.Summary.Should().Be(summary);
    }
}
