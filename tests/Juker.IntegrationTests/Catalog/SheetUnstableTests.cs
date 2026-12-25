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
    // Menos que os 10 s das respostas gravadas como lentas: quem espera por elas não passa.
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
        var start = factory.Time.GetUtcNow();

        // Quando a chamada já saiu e o relógio falso anda de 1 em 1 s até o comando acabar
        var run = factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLlenta"));
        await ArriveAsync(youtube, 1, run);
        await Eventually.UntilAsync(
            "o comando acaba",
            () => Task.FromResult(run.IsCompleted),
            Patience,
            Ct,
            () => factory.Time.Advance(TimeSpan.FromSeconds(1)),
            TimeSpan.FromMilliseconds(500));

        // Então ele acabou no quinto segundo, e não antes. Pelo relógio do sistema, o falso já teria andado mais de 8 s
        (await run).Should().Be(YouTubeShortcuts.NoAnswer);
        (factory.Time.GetUtcNow() - start).Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(5))
            .And.BeLessThan(TimeSpan.FromSeconds(8));
        youtube.Requests.Should().HaveCount(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Nova_tentativa_gasta_o_que_sobrou_dos_5_segundos()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        // Dado 4 s gastos até o 503
        var run = factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLretomada"));
        await ArriveAsync(youtube, 1, run);
        factory.Time.Advance(TimeSpan.FromSeconds(4));

        // Quando a segunda tentativa também demora, então só resta 1 s para ela
        await ArriveAsync(youtube, 2, run);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        (await run.WaitAsync(Patience, Ct)).Should().Be(YouTubeShortcuts.NoAnswer);
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Os_5_segundos_sao_de_cada_chamada_e_nao_do_comando()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        // Duas chamadas de 4 s cada uma
        var run = factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLdevagar"));
        await ArriveAsync(youtube, 1, run);
        factory.Time.Advance(TimeSpan.FromSeconds(4));
        await ArriveAsync(youtube, 2, run);
        factory.Time.Advance(TimeSpan.FromSeconds(4));

        (await run.WaitAsync(Patience, Ct)).Summary.Should().Be("Escrita 1 música.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-04")]
    public async Task Comando_cancelado_para_na_hora_sem_nova_tentativa_e_sem_planilha()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Ct);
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
