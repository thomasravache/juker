using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Admin;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O que acontece com o catálogo enquanto o YouTube não responde à conferência (SPEC-0038).</summary>
[Trait("Category", "Integration")]
public sealed class CheckTogetherTests(PostgresFixture db)
{
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-02")]
    public async Task Correcao_e_falha_na_TV_durante_a_chamada_nao_se_perdem()
    {
        // Dado três músicas já conferidas uma vez, com os dados do YouTube
        using var youtube = new ScriptedYouTube().Knows(
            new FakeVideo("confereJ001", "Evidências") { Channel = "Canal", Duration = "PT4M" },
            new FakeVideo("confereJ002", "Boate Azul") { Channel = "Canal", Duration = "PT4M" },
            new FakeVideo("confereJ003", "Garçom") { Channel = "Canal", Duration = "PT4M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet(
            "Evidências;Canal;clipe;confereJ001;4:00;", "Boate Azul;Canal;clipe;confereJ002;4:00;", "Garçom;Canal;clipe;confereJ003;4:00;"));
        await factory.CheckCatalogAsync();
        var corrected = await factory.SearchByTitleAsync(rock, "Evidências");
        var broken = await factory.SearchByTitleAsync(rock, "Boate Azul");
        var untouched = await factory.SearchByTitleAsync(rock, "Garçom");

        // E a resposta seguinte presa, com título e duração novos para a primeira e a terceira
        youtube.Knows(
            new FakeVideo("confereJ001", "Evidências (Clipe Oficial)") { Channel = "Canal", Duration = "PT5M" },
            new FakeVideo("confereJ003", "Garçom (Clipe Oficial)") { Channel = "Canal", Duration = "PT5M" });
        factory.Time.Advance(TimeSpan.FromHours(1));
        youtube.Hold();
        var check = factory.CheckCatalogAsync();
        await youtube.ArriveAsync(2, check);

        // Quando a planilha corrige a primeira e a TV tira a segunda do ar, e só então a resposta chega
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências do Bar;A Dupla;clipe;confereJ001;4:30;"));
        await factory.MarkUnplayableAsync(broken.MediaId);
        youtube.Release();

        // Então só a terceira entra na conta, e as outras duas ficam como a planilha e a TV as deixaram
        var output = await check;
        corrected = corrected with { Title = "Evidências do Bar", Artist = "A Dupla", Duration = new TimeSpan(0, 4, 30) };
        using (new AssertionScope())
        {
            output.Should().Be("Conferida 1: 0 saíram, 0 voltaram, 1 mudou.");
            (await factory.FindSongAsync(rock, corrected.MediaId)).Should().Be(corrected);
            (await factory.FindSongAsync(rock, broken.MediaId)).Should().Be(broken with { Playable = false });
            (await factory.FindSongAsync(rock, untouched.MediaId)).Should()
                .Be(untouched with { Title = "Garçom (Clipe Oficial)", Duration = TimeSpan.FromMinutes(5) });
        }

        // No dia seguinte a correção continua, e a que falhou volta: foi uma falha só
        await factory.RunJobsAfterAsync(Day);
        (await factory.FindSongAsync(rock, corrected.MediaId)).Should().Be(corrected with { Duration = TimeSpan.FromMinutes(5) });
        (await factory.FindSongAsync(rock, broken.MediaId)).Should().Be(broken);

        // E a falha durante a chamada foi contada: com a segunda, a música não volta mais
        await factory.MarkUnplayableAsync(broken.MediaId);
        await factory.RunJobsAfterAsync(Day);
        (await factory.FindSongAsync(rock, broken.MediaId)).Should().Be(broken with { Playable = false });
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Conferencia_espera_a_vez_da_importacao_e_depois_e_gravada()
    {
        // Dado uma música que mudou de duração, e a trava das músicas na mão de outra conexão, como a de uma importação
        using var youtube = new ScriptedYouTube().Knows(new FakeVideo("confereJ001", "Evidências") { Channel = "Canal", Duration = "PT5M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Canal;clipe;confereJ001;4:00;"));
        var song = await factory.SearchByTitleAsync(rock, "Evidências");
        await using var import = await SongsLock.TakeAsync(factory);

        // Quando o catálogo é conferido, então a gravação fica na espera, sem mudar nada
        var check = factory.CheckCatalogAsync();
        await import.ShouldHoldAsync(check);
        (await factory.FindSongAsync(rock, song.MediaId)).Should().Be(song);

        // E, quando a outra conexão acaba, ela é gravada
        await import.ReleaseAsync();
        (await check).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 1 mudou.");
        (await factory.FindSongAsync(rock, song.MediaId)).Should().Be(song with { Duration = TimeSpan.FromMinutes(5) });
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task Tarefa_e_comando_ao_mesmo_tempo_nao_dobram_a_conta()
    {
        // Dado uma música que mudou de duração e outra que o YouTube não conhece mais, importadas há 1 dia
        const string Counted = "Conferidas 2: 1 saiu, 0 voltaram, 1 mudou.";
        const string Nothing = "Conferidas 0: 0 saíram, 0 voltaram, 0 mudaram.";
        using var youtube = new ScriptedYouTube().Knows(new FakeVideo("confereJ001", "Evidências") { Channel = "Canal", Duration = "PT5M" });
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        factory.ConfigureServices(services => services.RecordEverything(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Canal;clipe;confereJ001;4:00;", "Boate Azul;Canal;clipe;confereJ002;4:00;"));
        factory.Time.Advance(Day);

        // Quando a tarefa diária e o check-catalog perguntam pelas mesmas duas
        youtube.Hold();
        var job = factory.RunDailyJobsAsync();
        await youtube.ArriveAsync(1, job);
        var command = factory.CheckCatalogAsync();
        await youtube.ArriveAsync(2, job, command);

        // E as respostas saem juntas, com as duas conferências na fila da trava antes de qualquer uma gravar
        await using (var songs = await SongsLock.TakeAsync(factory))
        {
            youtube.Release();
            await songs.ShouldHoldAsync(job, command);
            await songs.ReleaseAsync();
        }

        await job;
        var output = await command;

        // Então só quem gravou primeiro conta as duas, e o outro não conta nenhuma
        youtube.VideoLists.Select(call => call["id"]).Should().Equal("confereJ001,confereJ002", "confereJ001,confereJ002");
        logs.Records.Select(record => record.Message).Where(message => message.StartsWith("Conferida", StringComparison.Ordinal))
            .Should().BeEquivalentTo(Counted, Nothing);
        output.Should().BeOneOf(Counted, Nothing);
        (await factory.SearchByTitleAsync(rock, "Evidências")).Duration.Should().Be(TimeSpan.FromMinutes(5));
        (await factory.SearchAsync(rock, "Boate Azul")).Should().BeEmpty();
    }
}
