using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class SheetFromPlaylistTests(PostgresFixture db)
{
    private const string Source = "https://www.youtube.com/playlist?list=PLjukerTESTE01";

    // Os vídeos da playlist que não servem: não incorporáveis, longos, infantil e o que o YouTube não devolveu.
    private static readonly int[] LeftOut = [5, 8, 17, 21, 30, 40, 51];

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-01")]
    public async Task Playlist_vira_planilha_na_ordem_dela_e_entra_inteira_no_catalogo()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var database = await factory.ReadDatabaseAsync();

        // Quando a planilha é montada
        var (csv, summary) = await factory.WriteSheetAsync(Source, "--kind", "karaoke");

        // Então saem o BOM, o cabeçalho e os 45 vídeos que servem, na ordem da playlist
        csv.Should().StartWith("\uFEFFtitulo;artista;tipo;youtube;duracao;casa");
        var lines = YouTubeShortcuts.Lines(csv);
        lines.Should().HaveCount(46);
        lines.Skip(1).Select(line => line.Split(";karaoke;https://youtu.be/")[1][..11]).Should().Equal(
            Enumerable.Range(1, 52).Except(LeftOut).Select(number => $"teste{number.ToString("D2", CultureInfo.InvariantCulture)}-_Ab"));

        // Com o título e o canal como vieram, sem virar fórmula nem outra linha
        lines[1].Should().Be("Canção de Teste 01;Canal do João;karaoke;https://youtu.be/teste01-_Ab;3:01;");
        lines[3].Should().Be("\"'=HYPERLINK(\"\"http://evil.com\"\")\";Canal do João;karaoke;https://youtu.be/teste03-_Ab;5:03;");
        lines[4].Should().Be("\"Samba; ao \"\"vivo\"\" no quintal\";Trio Inventado;karaoke;https://youtu.be/teste04-_Ab;6:04;");
        lines.Should().ContainSingle(line => line.EndsWith("teste12-_Ab;10:00;", StringComparison.Ordinal));
        summary.Should().Be(
            "Escritas 45 músicas. Ficaram de fora 7: 3 sem permissão de tocar fora do YouTube, 2 acima de 10 min, "
            + "1 privada, 1 feita para crianças.");

        // Com 4 chamadas, e nada gravado
        youtube.Operations().Should().BeEquivalentTo("playlistItems", "playlistItems", "videos", "videos");
        (await factory.ReadDatabaseAsync()).Should().Equal(database);

        // E a saída, do jeito que veio, entra no catálogo com os títulos originais
        (await factory.ImportAsync(csv)).Should().Be("Importadas 45 músicas (45 novas, 0 atualizadas).");
        (await factory.SearchTitlesAsync(rock, "hyperlink")).Should().Equal("=HYPERLINK(\"http://evil.com\")");
        (await factory.SearchTitlesAsync(rock, "quintal")).Should().Equal("Samba; ao \"vivo\" no quintal");
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-01")]
    public async Task Playlist_vazia_ou_sem_nenhum_video_que_sirva_da_so_o_cabecalho()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        // Uma sem nada: não há vídeo para perguntar
        var (empty, emptySummary) = await factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLvazia"));
        YouTubeShortcuts.Lines(empty).Should().Equal(CatalogShortcuts.Header);
        emptySummary.Should().Be("Escritas 0 músicas.");
        youtube.Operations().Should().Equal("playlistItems");

        // E uma só com um vídeo privado, que está nela duas vezes e conta uma
        var (none, noneSummary) = await factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLprivada"));
        YouTubeShortcuts.Lines(none).Should().Equal(CatalogShortcuts.Header);
        noneSummary.Should().Be("Escritas 0 músicas. Ficou de fora 1: 1 privada.");
    }
}
