using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class SheetRefusedTests(PostgresFixture db)
{
    private const string WrongKind = "--kind aceita clipe, karaoke, letra, ao-vivo ou outro.";
    private const string WrongLimit = "--limit vai de 1 a 500.";
    private const string ValidSource = "https://www.youtube.com/playlist?list=PLjukerTESTE01";

    // Ninguém escuta aqui: se alguma chamada saísse, o texto seria o de quem não respondeu.
    private static readonly Uri ClosedPort = new("http://127.0.0.1:1/");

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-03")]
    public async Task Cada_recusa_do_YouTube_da_o_texto_dela_sem_repetir_a_chamada()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        foreach (var (playlist, text) in new[]
        {
            ("PLsumiu", YouTubeShortcuts.NotFound),
            ("PLfechada", YouTubeShortcuts.NotFound),
            ("PLcota", YouTubeShortcuts.NoQuota),
            ("PLlimite", YouTubeShortcuts.NoQuota),
            ("PLruim", YouTubeShortcuts.KeyRefused),
            ("PLchave", YouTubeShortcuts.KeyRefused),
            ("PLproibida", YouTubeShortcuts.KeyRefused),
            ("PLritmo", YouTubeShortcuts.NoAnswer),
            ("PLdemais", YouTubeShortcuts.NoAnswer),
        })
        {
            var before = youtube.Requests.Count;
            (await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist(playlist))).Should().Be(text, "é o caso de {0}", playlist);
            youtube.Requests.Should().HaveCount(before + 1, "a resposta 4xx de {0} não se repete", playlist);
        }

        // As duas que só recusam na primeira vez funcionam na segunda: a recusa era a da gravação
        foreach (var playlist in new[] { "PLsumiu", "PLdemais" })
        {
            (await factory.WriteSheetAsync(YouTubeShortcuts.Playlist(playlist))).Summary.Should().Be("Escrita 1 música.");
        }
    }

    [Theory]
    [InlineData("PLhtml")]
    [InlineData("PLsemlista")]
    [InlineData("PLsemcodigo")]
    [InlineData("PLsemtitulo")]
    [InlineData("PLduracao")]
    [Trait("Spec", "SPEC-0016:IT-03")]
    public async Task Resposta_que_nao_e_o_JSON_esperado_e_o_mesmo_que_nao_responder(string playlist)
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        (await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist(playlist))).Should().Be(YouTubeShortcuts.NoAnswer);
        youtube.Requests.Should().NotBeEmpty();
    }

    // O charset do cabeçalho não muda o que a resposta diz: vale a tabela de erros, e a resposta boa continua boa.
    [Fact]
    [Trait("Spec", "SPEC-0016:IT-03")]
    public async Task Charset_que_nao_existe_no_cabecalho_nao_quebra_o_comando()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        (await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLcharsetcota"))).Should().Be(YouTubeShortcuts.NoQuota);
        (await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLcharsethtml"))).Should().Be(YouTubeShortcuts.NoAnswer);
        (await factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLcharset"))).Summary.Should().Be("Escrita 1 música.");
    }

    [Theory]
    [InlineData("@ninguem", YouTubeShortcuts.NotFound)]
    [InlineData("@vazio", YouTubeShortcuts.NotFound)]
    [InlineData("@semenvios", YouTubeShortcuts.NoAnswer)]
    [Trait("Spec", "SPEC-0016:IT-03")]
    public async Task Canal_que_nao_existe_e_diferente_de_resposta_estranha(string channel, string text)
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        (await factory.RefuseSheetAsync(channel)).Should().Be(text);
        youtube.Operations().Should().Equal("channels");
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-03")]
    public async Task Erro_no_meio_nao_deixa_planilha_pela_metade()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        // A primeira página é boa e a segunda falha; ou a playlist é boa e os vídeos falham
        (await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLmeio"))).Should().Be(YouTubeShortcuts.NoQuota);
        (await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLnegada"))).Should().Be(YouTubeShortcuts.KeyRefused);
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-03")]
    public async Task Opcao_recusada_nao_chama_o_YouTube()
    {
        await using var factory = new JukerApiFactory(db).UseYouTube(ClosedPort);

        foreach (var source in new[]
        {
            "PLjukerTESTE01", "UCjukerTESTE02", "jukerteste", "https://www.youtube.com/c/jukerteste",
            "https://www.youtube.com/user/jukerteste", "https://www.youtube.com/watch?v=abcDEF123_-", "https://vimeo.com/1",
            "https://youtube.com.evil.com/playlist?list=PLjukerTESTE01",
            "https://www.youtube.com@evil.com/playlist?list=PLjukerTESTE01", "",
        })
        {
            (await factory.RefuseSheetAsync(source)).Should().Be(YouTubeShortcuts.NotFound, "--source é \"{0}\"", source);
        }

        foreach (var limit in new[] { "0", "501", "x", "-1", "1.5", "99999999999", "" })
        {
            (await factory.RefuseSheetAsync(ValidSource, "--limit", limit)).Should().Be(WrongLimit, "--limit é \"{0}\"", limit);
        }

        foreach (var kind in new[] { "show", "ao vivo", "0", "" })
        {
            (await factory.RefuseSheetAsync(ValidSource, "--kind", kind)).Should().Be(WrongKind, "--kind é \"{0}\"", kind);
        }

        // Só o que está certo chega a tentar
        (await factory.RefuseSheetAsync(ValidSource)).Should().Be(YouTubeShortcuts.NoAnswer);
        (await factory.RefuseSheetAsync("@jukerteste", "--limit", "500")).Should().Be(YouTubeShortcuts.NoAnswer);
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-03")]
    public async Task Com_varios_erros_vale_o_primeiro_na_ordem_das_opcoes()
    {
        await using var factory = new JukerApiFactory(db).UseYouTube(ClosedPort, key: null);

        (await factory.RefuseSheetAsync("vimeo", "--limit", "0", "--kind", "show")).Should().Be(WrongKind);
        (await factory.RefuseSheetAsync("vimeo", "--limit", "0")).Should().Be(WrongLimit);
        (await factory.RefuseSheetAsync("vimeo")).Should().Be(YouTubeShortcuts.NoKey);
    }

    [Theory]
    [InlineData("--source", ValidSource)]
    [InlineData("--kind", "clipe")]
    [Trait("Spec", "SPEC-0016:IT-03")]
    public async Task Sem_source_ou_sem_kind_o_leitor_de_comandos_recusa(string option, string value)
    {
        await using var factory = new JukerApiFactory(db).UseYouTube(ClosedPort);

        var result = await factory.RunAdminAsync(["youtube-csv", option, value]);

        result.ExitCode.Should().Be(1);
        result.Output.Should().BeEmpty();
        result.Error.Should().Contain(option is "--source" ? "--kind" : "--source").And.NotContain(YouTubeShortcuts.NoAnswer);
    }
}
