using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Admin;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O YouTube que falha, demora ou responde errado (SPEC-0014, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalFailureTests(PostgresFixture db)
{
    private const string Text = "Boate Azul Inconfundível";

    // Só para o teste não ficar parado se a busca não acabar: a demora das respostas é o teste que decide.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(8);

    private static readonly Action<ILogger, string, Exception?> LogLeak =
        LoggerMessage.Define<string>(LogLevel.Trace, new EventId(1, nameof(LogLeak)), "GET http://localhost/search?key={Key}");

    /// <summary>Cada falha e as chamadas que ela pode ter gerado.</summary>
    public static TheoryData<string, string[]> Failures => new()
    {
        { "503 duas vezes", ["search", "search"] },
        { "400", ["search"] },
        { "não é JSON", ["search"] },
        { "503 duas vezes nos vídeos", ["search", "videos", "videos"] },
    };

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-04")]
    public async Task Falha_do_servidor_ganha_uma_nova_tentativa_e_a_comanda_gasta_uma_busca_so()
    {
        using var youtube = new ScriptedYouTube().FailsSearch(HttpStatusCode.ServiceUnavailable);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        var found = await factory.FindOutsideAsync(rock, 12, Text);

        found.Items.Should().ContainSingle();
        found.SearchesLeft.Should().Be(4);
        youtube.Operations.Should().Equal("search", "search", "videos");
    }

    [Theory]
    [MemberData(nameof(Failures))]
    [Trait("Spec", "SPEC-0014:IT-04")]
    public async Task Falha_deixa_a_busca_indisponivel_e_devolve_a_vez_da_comanda(string failure, string[] calls)
    {
        using var youtube = new ScriptedYouTube();
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        factory.ConfigureServices(services => services.RecordEverything(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.FindOutsideAsync(rock, 12, "a que deu certo antes");
        var before = youtube.Operations.Count;
        Arm(youtube, failure);

        // Quando o YouTube falha
        var refused = await factory.SearchOutsideAsync(rock, 12, Text);

        // Então a comanda continua com as mesmas buscas
        refused.Error.Should().Be(ExternalShortcuts.Unavailable);
        youtube.Operations.Skip(before).Should().Equal(calls);
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(4);

        // E a falha não fica guardada: o mesmo texto, de novo, dá certo
        (await factory.FindOutsideAsync(rock, 12, Text)).Items.Should().ContainSingle();
        ShouldNotTell(factory, logs);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-04")]
    public async Task Resposta_que_passa_de_5_segundos_no_relogio_do_host_e_largada()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        youtube.Hold();

        // Quando a resposta fica presa e o relógio anda 6 s
        var search = factory.SearchOutsideAsync(rock, 12, Text);
        await youtube.ArriveAsync(1, search);
        factory.Time.Advance(TimeSpan.FromSeconds(6));

        (await search.WaitAsync(Patience, TestContext.Current.CancellationToken)).Error.Should().Be(ExternalShortcuts.Unavailable);
        youtube.Release();
        youtube.Operations.Should().Equal("search");
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(5);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-04")]
    public async Task As_duas_chamadas_da_busca_dividem_os_mesmos_5_segundos()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        youtube.Hold();
        var search = factory.SearchOutsideAsync(rock, 12, Text);

        // Dado 3 s gastos na primeira chamada; o relógio anda antes de ela ser solta, e a segunda já fica presa
        await youtube.ArriveAsync(1, search);
        factory.Time.Advance(TimeSpan.FromSeconds(3));
        youtube.ReleaseAndHold();
        await youtube.ArriveAsync(2, search);

        // Quando a segunda também leva 3 s, então as duas juntas passaram do limite
        factory.Time.Advance(TimeSpan.FromSeconds(3));
        (await search.WaitAsync(Patience, TestContext.Current.CancellationToken)).Error.Should().Be(ExternalShortcuts.Unavailable);
        youtube.Release();
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(5);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-04")]
    public async Task YouTube_que_nao_atende_nao_gasta_da_comanda_nem_poe_a_chave_no_log()
    {
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseYouTube(new Uri("http://127.0.0.1:1/"));
        factory.ConfigureServices(services => services.RecordEverything(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        (await factory.SearchOutsideAsync(rock, 12, Text)).Error.Should().Be(ExternalShortcuts.Unavailable);

        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(5);
        ShouldNotTell(factory, logs);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-04")]
    public async Task Chave_e_texto_nao_saem_na_telemetria_do_HttpClient()
    {
        using var youtube = new ScriptedYouTube().FailsSearch(HttpStatusCode.ServiceUnavailable);
        using var telemetry = new HttpClientTelemetry(youtube.BaseUrl.Port);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        await factory.FindOutsideAsync(rock, 12, Text);

        // Cada chamada, a que falhou também, deixa uma atividade com o endereço e uma medida da duração
        telemetry.Activities.Should().HaveCount(3).And.OnlyContain(activity => activity.Contains("/youtube/v3/", StringComparison.Ordinal));
        telemetry.Measurements.Where(measure => measure.StartsWith("http.client.request.duration", StringComparison.Ordinal))
            .Should().HaveCount(3);

        // E nenhuma conta a chave nem o texto
        string[] all = [.. telemetry.Activities, .. telemetry.Measurements];
        Mentioning(all, YouTubeShortcuts.Key).Should().BeEmpty();
        Mentioning(all, "Inconfundível").Should().BeEmpty();
    }

    private static void Arm(ScriptedYouTube youtube, string failure)
    {
        const HttpStatusCode Down = HttpStatusCode.ServiceUnavailable;
        _ = failure switch
        {
            "503 duas vezes" => youtube.FailsSearch(Down).FailsSearch(Down),
            "400" => youtube.FailsSearch(HttpStatusCode.BadRequest, ScriptedYouTube.ErrorBody("invalidParameter")),
            "não é JSON" => youtube.FailsSearch(HttpStatusCode.OK, "<!DOCTYPE html><html></html>"),
            "503 duas vezes nos vídeos" => youtube.FailsVideos(Down).FailsVideos(Down),
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "Falha desconhecida."),
        };
    }

    // Cada chamada deixa uma linha do módulo, e nem a chave nem o texto procurado estão no log inteiro.
    private static void ShouldNotTell(JukerApiFactory factory, RecordingLoggerProvider logs)
    {
        logs.Records.Should().Contain(record =>
            record.Category.StartsWith("Juker.Modules.Catalog", StringComparison.Ordinal)
            && record.Level >= LogLevel.Information
            && record.Message.Contains("search", StringComparison.Ordinal));
        Mentioning(logs, YouTubeShortcuts.Key).Should().BeEmpty();
        Mentioning(logs, "Inconfundível").Should().BeEmpty();

        // A mesma procura acha a chave quando ela está lá
        LogLeak(factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("System.Net.Http.HttpClient"), YouTubeShortcuts.Key, null);
        Mentioning(logs, YouTubeShortcuts.Key).Should().ContainSingle();
    }

    private static IEnumerable<string> Mentioning(RecordingLoggerProvider logs, string secret) =>
        Mentioning(logs.Records.Select(record => record.FullText), secret);

    private static IEnumerable<string> Mentioning(IEnumerable<string> texts, string secret) =>
        texts.Where(text => text.Contains(secret, StringComparison.OrdinalIgnoreCase)
            || text.Contains(Uri.EscapeDataString(secret), StringComparison.OrdinalIgnoreCase));
}
