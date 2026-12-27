using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Admin;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O YouTube que falha, demora ou responde errado a um link (SPEC-0046, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class LinkFailureTests(PostgresFixture db)
{
    // Só para o teste não ficar parado se a consulta não acabar.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(8);

    /// <summary>Cada falha e quantas chamadas ela gera.</summary>
    public static TheoryData<string, int> Failures => new()
    {
        { "503 duas vezes", 2 },
        { "cota no fim", 1 },
        { "400", 1 },
        { "não é JSON", 1 },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    [Trait("Spec", "SPEC-0046:IT-01")]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Falha_tem_o_texto_do_link_e_devolve_a_vez_da_comanda(string failure, int calls)
    {
        var videos = LinkShortcuts.Videos("falhou0", 10);
        using var logs = new RecordingLoggerProvider();
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        factory.ConfigureServices(services => services.RecordEverything(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        Arm(youtube, failure);

        // Quando o YouTube falha
        (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(videos[0].Id))).Error.Should().Be(LinkShortcuts.Unavailable);
        youtube.Operations.Should().HaveCount(calls).And.OnlyContain(operation => operation == "videos");

        // Então a comanda continua com os 10 links, e o mesmo vídeo, de novo, dá certo
        await factory.PasteAllAsync(rock, 12, videos);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);

        // E o log conta a chamada, sem dizer que vídeo era
        logs.Records.Should().Contain(record => record.Category.StartsWith("Juker.Modules.Catalog", StringComparison.Ordinal)
            && record.Message.Contains("videos", StringComparison.Ordinal));
        logs.Records.Select(record => record.FullText)
            .Where(text => text.Contains("falhou0", StringComparison.OrdinalIgnoreCase)
                || text.Contains(YouTubeShortcuts.Key, StringComparison.OrdinalIgnoreCase))
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("id")]
    [InlineData("status")]
    [InlineData("contentDetails")]
    [InlineData("snippet.title")]
    [Trait("Spec", "SPEC-0046:IT-01")]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Video_com_os_dados_estragados_e_falha_e_nao_gasta_o_link(string missing)
    {
        var videos = LinkShortcuts.Videos("estrago", 10);
        using var youtube = new ScriptedYouTube().Knows(videos[0] with { Missing = missing });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando o vídeo existe, mas vem pela metade
        (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(videos[0].Id))).Error.Should().Be(LinkShortcuts.Unavailable);
        youtube.Operations.Should().Equal("videos");

        // Então nada foi gasto, e o mesmo link dá certo quando ele vem inteiro
        youtube.Knows(videos);
        await factory.PasteAllAsync(rock, 12, videos);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Uma_falha_do_servidor_so_ganha_uma_nova_tentativa_e_gasta_um_link()
    {
        var videos = LinkShortcuts.Videos("denovo0", 10);
        using var youtube = new ScriptedYouTube().Knows(videos).FailsVideos(HttpStatusCode.ServiceUnavailable);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo(videos[0].Id));

        youtube.VideoLists.Should().HaveCount(2);
        await factory.PasteAllAsync(rock, 12, videos[1..]);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Resposta_que_passa_de_5_segundos_no_relogio_do_host_e_largada()
    {
        var videos = LinkShortcuts.Videos("demora0", 10);
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        youtube.Hold();

        // Quando a resposta fica presa e o relógio anda 6 s
        var pasting = factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(videos[0].Id));
        await youtube.ArriveAsync(1, pasting);
        factory.Time.Advance(TimeSpan.FromSeconds(6));

        (await pasting.WaitAsync(Patience, TestContext.Current.CancellationToken)).Error.Should().Be(LinkShortcuts.Unavailable);
        youtube.Release();

        // Então nada foi gasto
        await factory.PasteAllAsync(rock, 12, videos);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task YouTube_que_nao_atende_deixa_o_que_ja_se_conhece_funcionando()
    {
        await using var factory = new JukerApiFactory(db).UseYouTube(new Uri("http://127.0.0.1:1/"));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;catalogo001;4:38;"));

        (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo("nuncavisto1"))).Error.Should().Be(LinkShortcuts.Unavailable);

        (await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo("catalogo001"))).Title.Should().Be("Evidências");
    }

    private static void Arm(ScriptedYouTube youtube, string failure)
    {
        const HttpStatusCode Down = HttpStatusCode.ServiceUnavailable;
        _ = failure switch
        {
            "503 duas vezes" => youtube.FailsVideos(Down).FailsVideos(Down),
            "cota no fim" => youtube.FailsVideos(HttpStatusCode.Forbidden, ScriptedYouTube.ErrorBody("quotaExceeded")),
            "400" => youtube.FailsVideos(HttpStatusCode.BadRequest, ScriptedYouTube.ErrorBody("invalidParameter")),
            "não é JSON" => youtube.AnswersVideos("<!DOCTYPE html><html></html>"),
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Falha desconhecida."),
        };
    }
}
