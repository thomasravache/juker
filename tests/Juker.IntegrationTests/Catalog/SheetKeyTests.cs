using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class SheetKeyTests(PostgresFixture db)
{
    private static readonly string[] Operations = ["channels", "playlistItems", "videos"];

    private static readonly Action<ILogger, string, Exception?> LogLeak =
        LoggerMessage.Define<string>(LogLevel.Trace, new EventId(1, nameof(LogLeak)), "GET http://localhost/videos?key={Key}");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Spec", "SPEC-0016:IT-05")]
    public async Task Sem_chave_ou_com_ela_em_branco_o_comando_avisa_e_nao_chama_o_YouTube(string? key)
    {
        using var youtube = new FakeHttpServer();
        using var logs = new RecordingLoggerProvider();
        await using var factory = CreateFactory(youtube, logs, key);

        (await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLjukerTESTE01"))).Should().Be(YouTubeShortcuts.NoKey);

        youtube.Requests.Should().BeEmpty();
        CallLines(logs).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-05")]
    public async Task Chave_funciona_e_nao_aparece_na_saida_no_erro_nem_no_log()
    {
        using var youtube = new FakeHttpServer();
        using var logs = new RecordingLoggerProvider();
        await using var factory = CreateFactory(youtube, logs, YouTubeShortcuts.Key);

        // Quando sai uma planilha e o YouTube recusa outras duas
        var (csv, summary) = await factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLjukerTESTE01"));
        var noQuota = await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLcota"));
        var keyRefused = await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLproibida"));

        YouTubeShortcuts.Lines(csv).Should().HaveCount(46);
        noQuota.Should().Be(YouTubeShortcuts.NoQuota);
        keyRefused.Should().Be(YouTubeShortcuts.KeyRefused);

        // Então cada chamada levou a chave e deixou uma linha no log, no nível que o bar vê
        youtube.Requests.Should().HaveCount(6)
            .And.OnlyContain(request => request.Query.Contains($"key={YouTubeShortcuts.Key}", StringComparison.Ordinal));
        var calls = CallLines(logs);
        calls.Should().HaveCount(6).And.OnlyContain(line => line.Level >= LogLevel.Information);
        calls.Count(line => line.Message.Contains("playlistItems", StringComparison.Ordinal)).Should().Be(4);
        calls.Count(line => line.Message.Contains("videos", StringComparison.Ordinal)).Should().Be(2);

        // E a chave não está em lugar nenhum
        string.Join('\n', csv, summary, noQuota, keyRefused).Should().NotContain(YouTubeShortcuts.Key);
        WithKey(logs).Should().BeEmpty();

        // A mesma busca acha a chave quando ela está lá
        LogLeak(factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("System.Net.Http.HttpClient"), YouTubeShortcuts.Key, null);
        WithKey(logs).Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-05")]
    public async Task Chamada_com_nova_tentativa_deixa_uma_linha_so()
    {
        using var youtube = new FakeHttpServer();
        using var logs = new RecordingLoggerProvider();
        await using var factory = CreateFactory(youtube, logs, YouTubeShortcuts.Key);

        // As duas chamadas falham na primeira vez e dão certo na segunda
        await factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLinstavel"));

        youtube.Operations().Should().Equal("playlistItems", "playlistItems", "videos", "videos");
        CallLines(logs).Should().SatisfyRespectively(
            line => line.Message.Should().Contain("playlistItems"),
            line => line.Message.Should().Contain("videos"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0016:IT-05")]
    public async Task Chave_nao_aparece_quando_o_YouTube_nao_responde()
    {
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseYouTube(new Uri("http://127.0.0.1:1/"));
        factory.ConfigureServices(services => RecordEverything(services, logs));

        // A falha de conexão traz uma exceção, que também não pode levar o endereço para o log
        var error = await factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLjukerTESTE01"));

        error.Should().Be(YouTubeShortcuts.NoAnswer);
        CallLines(logs).Should().NotBeEmpty();
        WithKey(logs).Should().BeEmpty();
    }

    private JukerApiFactory CreateFactory(FakeHttpServer youtube, RecordingLoggerProvider logs, string? key)
    {
        var factory = new JukerApiFactory(db).UseYouTube(youtube, key);
        factory.ConfigureServices(services => RecordEverything(services, logs));
        return factory;
    }

    // Todos os níveis de todas as categorias, inclusive as do HttpClient, que escrevem o endereço da chamada.
    private static void RecordEverything(IServiceCollection services, RecordingLoggerProvider logs)
    {
        services.RemoveAll<ILoggerProvider>();
        services.AddSingleton<ILoggerProvider>(logs);
        services.PostConfigure<LoggerFilterOptions>(options =>
        {
            options.Rules.Clear();
            options.MinLevel = LogLevel.Trace;
        });
    }

    // As linhas do módulo que dizem qual operação foi chamada.
    private static IReadOnlyList<LogRecord> CallLines(RecordingLoggerProvider logs) =>
    [
        .. logs.Records.Where(record =>
            record.Category.StartsWith("Juker.Modules.Catalog", StringComparison.Ordinal)
            && Operations.Any(operation => record.Message.Contains(operation, StringComparison.Ordinal))),
    ];

    private static IEnumerable<LogRecord> WithKey(RecordingLoggerProvider logs) =>
        logs.Records.Where(record => record.FullText.Contains(YouTubeShortcuts.Key, StringComparison.OrdinalIgnoreCase));
}
