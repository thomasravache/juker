using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Admin;
using Juker.TestKit;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A conferência que o YouTube interrompe: o que já foi conferido fica, e o resto espera a vez seguinte (SPEC-0038).</summary>
[Trait("Category", "Integration")]
public sealed class InterruptedCheckTests(PostgresFixture db)
{
    private static readonly TimeSpan Imported = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan Updated = new(0, 4, 10);

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Falha_nao_muda_nada_e_a_vez_seguinte_continua_do_ponto_em_que_parou()
    {
        // Dado 51 músicas importadas há 1 dia
        string[] codes = [.. Enumerable.Range(1, 51).Select(number => $"confereH{number:D3}")];
        var firstCall = string.Join(',', codes[..50]);
        var lastCall = codes[50];
        using var youtube = new FakeHttpServer();
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseRecordings(youtube, "check-cota");
        factory.ConfigureServices(services => services.RecordEverything(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var importedAt = factory.Time.GetUtcNow();
        await factory.ImportAsync(
            CatalogShortcuts.Sheet([.. codes.Select((code, index) => $"Música {index + 1:D3};Canal da Casa;clipe;{code};3:00;sim")]), "rock");
        var before = await factory.GetPlaylistAsync(rock);
        before.Should().HaveCount(51).And.OnlyContain(song => song.Duration == Imported);

        // Quando o YouTube está fora do ar, com a nova tentativa, então nada muda e a tarefa termina sem erro
        await factory.RunJobsAfterAsync(TimeSpan.FromDays(1));
        youtube.AskedCodes().Should().Equal(firstCall, firstCall);
        (await factory.GetPlaylistAsync(rock)).Should().Equal(before);
        (await factory.GetHealthAsync(rock)).OldestCheck.Should().Be(importedAt);
        CheckLines(logs).Should().Equal((LogLevel.Warning, YouTubeShortcuts.NoAnswer));

        // Quando a cota acaba na segunda chamada, então as 50 primeiras já estão conferidas, e a última espera
        await factory.RunJobsAfterAsync(TimeSpan.FromHours(24));
        var secondRun = factory.Time.GetUtcNow();
        youtube.AskedCodes().Skip(2).Should().Equal(firstCall, lastCall);
        (await factory.GetPlaylistAsync(rock)).Select(song => song.Duration).Should().Equal([.. Enumerable.Repeat(Updated, 50), Imported]);
        (await factory.GetHealthAsync(rock)).OldestCheck.Should().Be(importedAt);
        CheckLines(logs).Skip(1).Should().Equal((LogLevel.Warning, YouTubeShortcuts.NoQuota));

        // Quando a tarefa roda 10 horas depois, então só a última é pedida
        await factory.RunJobsAfterAsync(TimeSpan.FromHours(10));
        youtube.AskedCodes().Skip(4).Should().Equal(lastCall);
        (await factory.GetPlaylistAsync(rock)).Should().HaveCount(51).And.OnlyContain(song => song.Duration == Updated);
        (await factory.GetHealthAsync(rock)).OldestCheck.Should().Be(secondRun);
        CheckLines(logs).Skip(2).Should().Equal((LogLevel.Information, "Conferida 1: 0 saíram, 0 voltaram, 1 mudou."));
    }

    // As linhas da conferência, com o texto que a pessoa conhece do comando. Em volta dele, o log pode dizer mais.
    private static IEnumerable<(LogLevel Level, string Text)> CheckLines(RecordingLoggerProvider logs)
    {
        string[] texts = [YouTubeShortcuts.NoAnswer, YouTubeShortcuts.NoQuota, "Conferida 1: 0 saíram, 0 voltaram, 1 mudou."];
        return
            from record in logs.Records
            where record.Message.Contains("Conferida", StringComparison.Ordinal) || texts.Any(text => record.Message.Contains(text, StringComparison.Ordinal))
            select (record.Level, texts.FirstOrDefault(text => record.Message.Contains(text, StringComparison.Ordinal)) ?? record.Message);
    }
}
