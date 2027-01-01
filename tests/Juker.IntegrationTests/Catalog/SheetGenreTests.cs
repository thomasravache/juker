using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary><c>youtube-csv --genre</c>: a playlist inteira com os mesmos gêneros (SPEC-0056, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class SheetGenreTests(PostgresFixture db)
{
    private const string Source = "https://www.youtube.com/playlist?list=PLjukerTESTE01";

    private const string WrongKind = "--kind aceita clipe, karaoke, letra, ao-vivo ou outro.";
    private const string WrongLimit = "--limit vai de 1 a 500.";
    private const string WrongGenre =
        "--genre aceita rock, pop, sertanejo, samba, mpb, forro, funk, rap, eletronica, reggae, axe, brega, gospel ou blues-jazz.";

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-02")]
    public async Task Playlist_inteira_sai_com_o_genero_em_toda_linha_e_entra_assim_no_catalogo()
    {
        // Dado a planilha da playlist sem a opção e as chamadas que ela pediu
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var (today, todaySummary) = await factory.WriteSheetAsync(Source);
        string[] calls = [.. youtube.Operations()];
        var songs = YouTubeShortcuts.Lines(today).Skip(1).ToList();
        songs.Should().HaveCount(45);

        // Quando ela sai com --genre rock
        var (csv, summary) = await factory.WriteSheetAsync(Source, "--genre", "rock");

        // Então são as mesmas linhas, cada uma com rock no fim, com as mesmas chamadas e a mesma conta
        csv.Should().StartWith($"\uFEFF{GenreShortcuts.Header}");
        YouTubeShortcuts.Lines(csv).Should().Equal([GenreShortcuts.Header, .. songs.Select(song => $"{song};rock")]);
        summary.Should().Be(todaySummary);
        youtube.Operations().Skip(calls.Length).Should().BeEquivalentTo(calls);

        // E a saída, do jeito que veio, entra no catálogo com Rock em todas
        (await factory.ImportAsync(csv)).Should().Be("Importadas 45 músicas (45 novas, 0 atualizadas).");
        (await factory.ReadGenresAsync()).Should().HaveCount(45).And.OnlyContain(song => song.Genres == Genres.Rock);
    }

    [Theory]
    [InlineData("rock,pop")]
    [InlineData(" POP , Rock ")]
    [Trait("Spec", "SPEC-0056:IT-02")]
    public async Task Varios_generos_sao_lidos_como_na_planilha_e_vao_juntos_em_toda_linha(string typed)
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        var (csv, _) = await factory.WriteSheetAsync("@jukerteste", "--limit", "3", "--house", "--genre", typed);

        YouTubeShortcuts.Lines(csv).Should().Equal(
            GenreShortcuts.Header,
            "Moda Inventada;Canal do João;clipe;https://youtu.be/videoAAAA01;4:38;sim;rock,pop",
            "Baião Inventado;Trio Inventado;clipe;https://youtu.be/videoBBBB02;0:45;sim;rock,pop");
    }

    [Fact]
    [Trait("Spec", "SPEC-0056:IT-02")]
    public async Task Genero_vazio_ou_desconhecido_e_recusado_depois_do_tipo_e_do_limite_e_antes_de_qualquer_chamada()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        foreach (var genre in new[] { "roque", "rock,roque", "" })
        {
            (await factory.RefuseSheetAsync(Source, "--genre", genre)).Should().Be(WrongGenre, "--genre é \"{0}\"", genre);
        }

        // Com vários erros, vale o primeiro na ordem das opções
        (await factory.RefuseSheetAsync(Source, "--genre", "roque", "--limit", "0", "--kind", "show")).Should().Be(WrongKind);
        (await factory.RefuseSheetAsync(Source, "--genre", "roque", "--limit", "0")).Should().Be(WrongLimit);

        youtube.Requests.Should().BeEmpty();
    }
}
