using System.Globalization;
using AwesomeAssertions;
using Juker.Infrastructure.Cli;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class SheetUnstableTests(PostgresFixture db)
{
    // Só para o teste não ficar parado se o comando não acabar: a demora das respostas é o teste que decide.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(8);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Falha_do_servidor_ganha_uma_nova_tentativa_e_so_uma()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        // 503 na playlist e 502 nos vídeos, e depois 200: funciona
        var (csv, summary) = await factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLinstavel"));
        YouTubeShortcuts.Lines(csv).Should().HaveCount(2);
        summary.Should().Be("Escrita 1 música.");
        youtube.Operations().Should().Equal("playlistItems", "playlistItems", "videos", "videos");

        // 500, 503 e só então 200: a terceira não é pedida
        (await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLfora"))).Should().Be(YouTubeShortcuts.NoAnswer);
        youtube.Requests.Should().HaveCount(6);
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Conexao_que_cai_ganha_uma_nova_tentativa()
    {
        await using var youtube = await DroppingServer.StartAsync(Ct);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube.BaseUrl);

        // A primeira conexão cai e a segunda responde uma playlist vazia
        var (_, summary) = await factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLcaiu"));

        summary.Should().Be("Escritas 0 músicas.");
        youtube.Requests.Should().Be(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Resposta_que_demora_e_largada_quando_o_relogio_passa_de_5_segundos()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        youtube.HoldAnswers();

        // Dada a chamada no ar, quando o relógio falso chega aos 5 s e só depois a resposta boa sai
        var run = factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLlenta"));
        await ArriveAsync(youtube, 1, run);
        factory.Time.Advance(TimeSpan.FromSeconds(5));
        youtube.ReleaseAnswer();

        // Então ela já não vale. Se o limite fosse do relógio do sistema, ela seria aceita e os vídeos, pedidos
        (await run.WaitAsync(Patience, Ct)).Should().Be(YouTubeShortcuts.NoAnswer);
        youtube.Requests.Should().HaveCount(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Nova_tentativa_gasta_o_que_sobrou_dos_5_segundos()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        youtube.HoldAnswers();

        // Dado 4 s gastos até o 503
        var run = factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLretomada"));
        await ArriveAsync(youtube, 1, run);
        factory.Time.Advance(TimeSpan.FromSeconds(4));
        youtube.ReleaseAnswer();

        // Quando a segunda tentativa também demora, então só resta 1 s para ela: a resposta boa sai tarde demais
        await ArriveAsync(youtube, 2, run);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        youtube.ReleaseAnswer();
        (await run.WaitAsync(Patience, Ct)).Should().Be(YouTubeShortcuts.NoAnswer);
        youtube.Requests.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Os_5_segundos_sao_de_cada_chamada_e_nao_do_comando()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        youtube.HoldAnswers();

        // Duas chamadas de 4,9 s cada uma: nenhuma chega ao limite
        var run = factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLdevagar"));
        foreach (var call in new[] { 1, 2 })
        {
            await ArriveAsync(youtube, call, run);
            factory.Time.Advance(TimeSpan.FromSeconds(4.9));
            youtube.ReleaseAnswer();
        }

        (await run.WaitAsync(Patience, Ct)).Summary.Should().Be("Escrita 1 música.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Comando_cancelado_para_na_hora_sem_nova_tentativa_e_sem_planilha()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        youtube.HoldAnswers();
        await using var output = new StringWriter(CultureInfo.InvariantCulture);

        // Quando a pessoa desiste com a chamada no ar e o relógio parado
        var run = factory.Services.GetRequiredService<AdminCommandRunner>().RunAsync(
            ["youtube-csv", "--source", YouTubeShortcuts.Playlist("PLlenta"), "--kind", "clipe"],
            new AdminConsole(TextReader.Null, output, TextWriter.Null),
            cancellation.Token);
        await ArriveAsync(youtube, 1, run);
        await cancellation.CancelAsync();

        (await run.WaitAsync(Patience, Ct)).Should().Be(1);
        output.ToString().Should().BeEmpty();
        youtube.Requests.Should().HaveCount(1);
    }

    // O comando que acaba antes da hora também encerra a espera, e a conta mostra o que faltou.
    private static async Task ArriveAsync(FakeHttpServer youtube, int requests, Task run)
    {
        await Eventually.UntilAsync(
            $"{requests} chamadas chegam ao YouTube",
            () => Task.FromResult(youtube.Requests.Count >= requests || run.IsCompleted),
            TimeSpan.FromSeconds(30),
            Ct);
        youtube.Requests.Should().HaveCount(requests);
    }
}
