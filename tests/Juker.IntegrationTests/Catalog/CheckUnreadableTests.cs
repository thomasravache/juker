using System.Net;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Admin;
using Juker.TestKit;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Vídeos estranhos no meio de uma resposta boa do YouTube (SPEC-0038, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class CheckUnreadableTests(PostgresFixture db)
{
    // Uma chamada de 50 e outra de uma só. Na planilha todas têm 3 min; no YouTube, 4.
    private static readonly string[] Codes = [.. Enumerable.Range(1, 51).Select(number => $"confereL{number:D3}")];
    private static readonly string TwoCalls = CatalogShortcuts.Sheet([.. Codes.Select(code => $"Música {code};Canal;clipe;{code};3:00;sim")]);

    [Theory]
    [InlineData("snippet.title", "PT4M")]
    [InlineData(null, "P1W")]
    [InlineData("snippet", "PT4M")]
    [InlineData("status", "PT4M")]
    [InlineData("contentDetails", "PT4M")]
    [InlineData("snippet.channelTitle", "PT4M")]
    [InlineData(null, "PT4M", "   ")]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Video_ilegivel_fica_sem_conferir_e_nao_para_os_outros(string? missing, string duration, string title = "Música")
    {
        // Dado 51 músicas de 3 min, que o YouTube diz terem 4: a primeira vem ilegível, e a segunda não vem
        using var youtube = new ScriptedYouTube()
            .Knows(Video(Codes[0]) with { Title = title, Duration = duration, Missing = missing })
            .Knows([.. Codes[2..].Select(Video)]);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoCalls, "rock");
        var imported = await factory.HouseByCodeAsync(rock);
        var importedAt = factory.Time.GetUtcNow();
        factory.Time.Advance(TimeSpan.FromHours(1));

        // Quando o catálogo é conferido, então a ilegível não entra em conta nenhuma, e os dois grupos são conferidos
        (await factory.CheckCatalogAsync()).Should().Be("Conferidas 50: 1 saiu, 0 voltaram, 49 mudaram.");
        youtube.VideoLists.Should().HaveCount(2);

        // E ela continua como estava, sem conferência nova, enquanto a que não veio sai do ar
        var house = await factory.HouseByCodeAsync(rock);
        house.Should().HaveCount(50).And.NotContainKey(Codes[1]);
        house[Codes[0]].Should().Be(imported[Codes[0]]);
        house.Values.Except([house[Codes[0]]]).Should().OnlyContain(song => song.Duration == TimeSpan.FromMinutes(4));
        (await factory.GetHealthAsync(rock)).OldestCheck.Should().Be(importedAt);
    }

    [Theory]
    [InlineData("status")]
    [InlineData("contentDetails")]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task Todos_ilegiveis_e_falha_e_ninguem_sai_do_ar(string missing)
    {
        using var youtube = new ScriptedYouTube().Knows(
            new FakeVideo("confereL001", "Evidências") { Channel = "Canal", Duration = "PT4M", Missing = missing },
            new FakeVideo("confereL002", "Boate Azul") { Channel = "Canal", Duration = "PT4M", Missing = missing });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Canal;clipe;confereL001;3:00;sim", "Boate Azul;Canal;clipe;confereL002;3:00;sim"), "rock");
        var imported = await factory.GetPlaylistAsync(rock);
        var health = await factory.GetHealthAsync(rock);
        factory.Time.Advance(TimeSpan.FromHours(1));

        (await factory.RunRefusedAsync("check-catalog")).Should().Be(YouTubeShortcuts.NoAnswer);

        (await factory.GetPlaylistAsync(rock)).Should().Equal(imported);
        (await factory.GetHealthAsync(rock)).Should().Be(health);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Tarefa_diaria_com_todos_ilegiveis_termina_sem_erro_e_avisa_no_log()
    {
        using var youtube = new ScriptedYouTube().Knows([.. Codes.Select(code => Video(code) with { Missing = "status" })]);
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        factory.ConfigureServices(services => services.RecordEverything(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoCalls, "rock");
        var imported = await factory.GetPlaylistAsync(rock);
        var health = await factory.GetHealthAsync(rock);

        // Quando a tarefa roda no dia seguinte, então ela não é dada como falha, e os dois grupos são pedidos
        await factory.RunJobsAfterAsync(TimeSpan.FromDays(1));
        youtube.VideoLists.Should().HaveCount(2);

        // E o log diz que o YouTube não respondeu, e quantas não deu para ler
        logs.Records.Should().ContainSingle(
            record => record.Level == LogLevel.Warning && record.Message.Contains(YouTubeShortcuts.NoAnswer, StringComparison.Ordinal));
        UnreadableWarnings(logs).Should().ContainSingle().Which.Should().MatchRegex(@"\b51\b");
        logs.Errors.Should().BeEmpty();
        (await factory.GetPlaylistAsync(rock)).Should().Equal(imported);
        (await factory.GetHealthAsync(rock)).Should().Be(health);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Log_tem_um_aviso_por_conferencia_com_o_total_e_ate_10_codigos_pedidos()
    {
        // Dado 12 ilegíveis no primeiro grupo e a do segundo também, e no começo da resposta uma que ninguém pediu
        const string Intruder = "intruso0001";
        using var youtube = new ScriptedYouTube()
            .AnswersVideos(Body(
            [
                Video(Intruder) with { Missing = "status" },
                .. Codes[..12].Select(code => Video(code) with { Missing = "status" }),
                .. Codes[12..50].Select(Video),
            ]))
            .Knows(Video(Codes[50]) with { Missing = "status" });
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        factory.ConfigureServices(services => services.RecordEverything(logs));
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoCalls, "rock");

        (await factory.CheckCatalogAsync()).Should().Be("Conferidas 38: 0 saíram, 0 voltaram, 38 mudaram.");

        // Então o aviso é um só, conta as 13 e mostra as 10 primeiras
        var warning = UnreadableWarnings(logs).Should().ContainSingle().Subject;
        warning.Should().MatchRegex(@"\b13\b").And.NotContain(Intruder);
        Codes.Where(code => warning.Contains(code, StringComparison.Ordinal)).Should().Equal(Codes[..10]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Aviso_dos_ilegiveis_sai_tambem_quando_a_cota_acaba_depois()
    {
        using var youtube = new ScriptedYouTube()
            .AnswersVideos(Body([Video(Codes[0]) with { Missing = "status" }, .. Codes[1..50].Select(Video)]))
            .FailsVideos(HttpStatusCode.Forbidden, ScriptedYouTube.ErrorBody("quotaExceeded"));
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        factory.ConfigureServices(services => services.RecordEverything(logs));
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoCalls, "rock");

        (await factory.RunRefusedAsync("check-catalog")).Should().Be(YouTubeShortcuts.NoQuota);

        UnreadableWarnings(logs).Should().ContainSingle().Which.Should().MatchRegex(@"\b1\b").And.Contain(Codes[0]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Emoji_partido_deixa_so_aquela_musica_sem_conferir_e_sai_no_aviso()
    {
        // Dado o primeiro grupo com um emoji partido na primeira música e sem a segunda
        const string Mark = "TITULO";
        var body = Body([Video(Codes[0]) with { Title = Mark }, .. Codes[2..50].Select(Video)]);
        using var youtube = new ScriptedYouTube()
            .AnswersVideos(body.Replace(Mark, "Emoji partido \\ud83d", StringComparison.Ordinal))
            .Knows(Video(Codes[50]));
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        factory.ConfigureServices(services => services.RecordEverything(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoCalls, "rock");
        var imported = await factory.HouseByCodeAsync(rock);

        (await factory.CheckCatalogAsync()).Should().Be("Conferidas 50: 1 saiu, 0 voltaram, 49 mudaram.");

        (await factory.HouseByCodeAsync(rock))[Codes[0]].Should().Be(imported[Codes[0]]);
        UnreadableWarnings(logs).Should().ContainSingle().Which.Should().MatchRegex(@"\b1\b").And.Contain(Codes[0]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task So_um_intruso_legivel_e_falha_e_ninguem_sai_do_ar()
    {
        // Dado a primeira música ilegível, as outras ausentes e um vídeo bom que ninguém pediu, e o segundo grupo ilegível
        using var youtube = new ScriptedYouTube()
            .AnswersVideos(Body([Video(Codes[0]) with { Missing = "status" }, Video("intruso0001")]))
            .Knows(Video(Codes[50]) with { Missing = "status" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoCalls, "rock");
        var imported = await factory.GetPlaylistAsync(rock);

        (await factory.RunRefusedAsync("check-catalog")).Should().Be(YouTubeShortcuts.NoAnswer);

        (await factory.GetPlaylistAsync(rock)).Should().Equal(imported);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("status")]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task Resposta_so_com_um_intruso_e_falha_e_ninguem_sai_do_ar(string? missing)
    {
        using var youtube = new ScriptedYouTube().AnswersVideos(Body([Video("intruso0001") with { Missing = missing }]));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet($"Evidências;Canal;clipe;{Codes[0]};3:00;sim"), "rock");
        var imported = await factory.GetPlaylistAsync(rock);

        (await factory.RunRefusedAsync("check-catalog")).Should().Be(YouTubeShortcuts.NoAnswer);

        (await factory.GetPlaylistAsync(rock)).Should().Equal(imported);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Ilegivel_sozinha_no_segundo_grupo_nao_e_falha()
    {
        using var youtube = new ScriptedYouTube().Knows([.. Codes[..50].Select(Video), Video(Codes[50]) with { Missing = "snippet.title" }]);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoCalls, "rock");
        var imported = await factory.HouseByCodeAsync(rock);
        var importedAt = factory.Time.GetUtcNow();
        factory.Time.Advance(TimeSpan.FromHours(1));

        (await factory.CheckCatalogAsync()).Should().Be("Conferidas 50: 0 saíram, 0 voltaram, 50 mudaram.");

        (await factory.HouseByCodeAsync(rock))[Codes[50]].Should().Be(imported[Codes[50]]);
        (await factory.GetHealthAsync(rock)).OldestCheck.Should().Be(importedAt);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Grupo_sem_nenhuma_legivel_fica_como_estava_e_o_seguinte_e_conferido()
    {
        // Dado o primeiro grupo todo ilegível, menos a segunda música, que nem veio
        using var youtube = new ScriptedYouTube()
            .Knows([.. Codes[2..50].Append(Codes[0]).Select(code => Video(code) with { Missing = "status" })])
            .Knows(Video(Codes[50]));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoCalls, "rock");
        var imported = await factory.GetPlaylistAsync(rock);
        var importedAt = factory.Time.GetUtcNow();
        factory.Time.Advance(TimeSpan.FromHours(1));

        // Quando o catálogo é conferido, então só a do segundo grupo entra na conta
        (await factory.CheckCatalogAsync()).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 1 mudou.");

        // E nada muda no primeiro, nem a que não veio: dessa resposta não se conclui nada
        (await factory.GetPlaylistAsync(rock)).Should().Equal([.. imported.Take(50), imported[50] with { Duration = TimeSpan.FromMinutes(4) }]);
        (await factory.GetHealthAsync(rock)).OldestCheck.Should().Be(importedAt);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task Item_sem_id_e_falha_e_ninguem_do_grupo_sai_do_ar()
    {
        // Dado três músicas, e a resposta com a do meio sem id: não dá para saber de quem é o item
        using var youtube = new ScriptedYouTube().Knows(Video(Codes[0]), Video(Codes[1]) with { Missing = "id" }, Video(Codes[2]));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(
            CatalogShortcuts.Sheet([.. Codes[..3].Select(code => $"Música {code};Canal;clipe;{code};3:00;sim")]), "rock");
        var imported = await factory.GetPlaylistAsync(rock);
        var health = await factory.GetHealthAsync(rock);
        factory.Time.Advance(TimeSpan.FromHours(1));

        (await factory.RunRefusedAsync("check-catalog")).Should().Be(YouTubeShortcuts.NoAnswer);

        (await factory.GetPlaylistAsync(rock)).Should().Equal(imported);
        (await factory.GetHealthAsync(rock)).Should().Be(health);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-01")]
    public async Task Titulo_e_canal_compridos_sao_cortados_em_200_letras_sem_partir_emoji()
    {
        // Dado uma música conferida, que acompanha o título e o canal do YouTube
        var letters = new string('a', 199);
        using var youtube = new ScriptedYouTube().Knows(new FakeVideo("confereL001", "Evidências") { Channel = "Canal", Duration = "PT4M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Canal;clipe;confereL001;4:00;sim"), "rock");
        await factory.CheckCatalogAsync();

        // Quando os dois passam de 200, e no canal o corte cai no meio de um emoji, que ocupa duas posições
        youtube.Knows(new FakeVideo("confereL001", $"{letters}bc") { Channel = $"{letters}🎤 e mais", Duration = "PT4M" });
        (await factory.CheckCatalogAsync()).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 1 mudou.");

        // Então o emoji fica inteiro ou não fica
        var song = (await factory.GetPlaylistAsync(rock)).Should().ContainSingle().Subject;
        song.Title.Should().Be($"{letters}b");
        song.Artist.Should().BeOneOf(letters, $"{letters}🎤");

        // E o texto cortado não parece correção: a mesma resposta não muda nada, e o título seguinte vale
        (await factory.CheckCatalogAsync()).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 0 mudaram.");
        youtube.Knows(new FakeVideo("confereL001", "Título Novo") { Channel = "Canal Novo", Duration = "PT4M" });
        await factory.CheckCatalogAsync();
        (await factory.GetPlaylistAsync(rock)).Should().Equal(song with { Title = "Título Novo", Artist = "Canal Novo" });
    }

    // Os avisos com código de música: os da falha da conferência não têm nenhum.
    private static IReadOnlyList<string> UnreadableWarnings(RecordingLoggerProvider logs) =>
    [
        .. logs.Records
            .Where(record => record.Level == LogLevel.Warning && record.Message.Contains("confereL", StringComparison.Ordinal))
            .Select(record => record.Message),
    ];

    private static string Body(IEnumerable<FakeVideo> videos) => new JsonObject
    {
        ["kind"] = "youtube#videoListResponse",
        ["items"] = new JsonArray([.. videos.Select(video => video.ToListed())]),
    }.ToJsonString();

    private static FakeVideo Video(string code) => new(code, $"Música {code}") { Channel = "Canal", Duration = "PT4M" };
}
