using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Admin;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary><c>juker admin check-catalog</c>: a frase das contas, os textos das falhas e o segredo da chave (SPEC-0038).</summary>
[Trait("Category", "Integration")]
public sealed class CheckCommandTests(PostgresFixture db)
{
    private static readonly Action<ILogger, string, Exception?> LogLeak =
        LoggerMessage.Define<string>(LogLevel.Trace, new EventId(1, nameof(LogLeak)), "GET http://localhost/videos?key={Key}");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task Sem_chave_ou_com_ela_em_branco_avisa_e_nao_chama_o_YouTube(string? key)
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube, key);
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CheckShortcuts.SixSongs, "rock");

        (await factory.RunRefusedAsync("check-catalog")).Should().Be(YouTubeShortcuts.NoKey);

        youtube.Requests.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task Cada_falha_tem_o_texto_dela_e_a_chave_nao_aparece_em_lugar_nenhum()
    {
        // Dado as seis músicas importadas agora, e um registrador de log em que cabe tudo
        using var youtube = new FakeHttpServer();
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseRecordings(youtube, "check-comando");
        factory.ConfigureServices(services => services.RecordEverything(logs));
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CheckShortcuts.SixSongs, "rock");

        // Quando o YouTube recusa pela cota, recusa a chave, responde 404, responde outro corpo e cai, com a nova tentativa
        var errors = new List<string>();
        for (var run = 0; run < 5; run++)
        {
            errors.Add(await factory.RunRefusedAsync("check-catalog"));
        }

        // Então cada falha sai com 1, sem stdout e com o texto dela, e a sexta vez dá certo com as contas certas
        errors.Should().Equal(
            YouTubeShortcuts.NoQuota, YouTubeShortcuts.KeyRefused, YouTubeShortcuts.NoAnswer, YouTubeShortcuts.NoAnswer, YouTubeShortcuts.NoAnswer);
        var output = await factory.CheckCatalogAsync();
        output.Should().Be("Conferidas 6: 4 saíram, 0 voltaram, 1 mudou.");
        youtube.AskedCodes().Should().HaveCount(7).And.OnlyContain(codes => codes == CheckShortcuts.SixCodes);

        // E a chave, que foi em todas as chamadas, não aparece em stdout, stderr nem log
        youtube.Requests.Should().OnlyContain(request => request.Query.Contains($"key={YouTubeShortcuts.Key}", StringComparison.Ordinal));
        string.Join('\n', [.. errors, output]).Should().NotContain(YouTubeShortcuts.Key);
        WithKey(logs).Should().BeEmpty();

        // A mesma procura acha a chave quando ela está lá
        LogLeak(factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("System.Net.Http.HttpClient"), YouTubeShortcuts.Key, null);
        WithKey(logs).Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task Catalogo_vazio_nao_chama_o_YouTube()
    {
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);

        (await factory.CheckCatalogAsync()).Should().Be("Conferidas 0: 0 saíram, 0 voltaram, 0 mudaram.");

        youtube.Requests.Should().BeEmpty();
    }

    private static IEnumerable<LogRecord> WithKey(RecordingLoggerProvider logs) =>
        logs.Records.Where(record => record.FullText.Contains(YouTubeShortcuts.Key, StringComparison.OrdinalIgnoreCase));
}
