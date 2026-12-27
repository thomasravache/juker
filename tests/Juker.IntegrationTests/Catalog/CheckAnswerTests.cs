using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Respostas boas do YouTube em que falta alguma coisa (SPEC-0038, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class CheckAnswerTests(PostgresFixture db)
{
    private static readonly string TwoSongs = CatalogShortcuts.Sheet("Evidências;Canal;clipe;confereJ001;4:00;", "Boate Azul;Canal;clipe;confereJ002;4:00;");

    [Theory]
    [InlineData(null)]
    [InlineData("P0D")]
    [Trait("Spec", "SPEC-0038:IT-01")]
    public async Task Video_sem_duracao_sai_do_ar_e_continua_no_FindAsync_com_a_duracao_antiga(string? duration)
    {
        using var youtube = new ScriptedYouTube().Knows(
            new FakeVideo("confereJ001", "Evidências") { Channel = "Canal", Duration = duration },
            new FakeVideo("confereJ002", "Boate Azul") { Channel = "Canal", Duration = "PT4M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoSongs);
        var song = await factory.SearchByTitleAsync(rock, "Evidências");

        (await factory.CheckCatalogAsync()).Should().Be("Conferidas 2: 1 saiu, 0 voltaram, 0 mudaram.");

        (await factory.SearchAsync(rock, "Evidências")).Should().BeEmpty();
        (await factory.FindSongAsync(rock, song.MediaId)).Should().Be(song with { Playable = false });
        (await factory.SearchTitlesAsync(rock, "Boate Azul")).Should().Equal("Boate Azul");
    }

    [Theory]
    [InlineData("""{ "kind": "youtube#videoListResponse" }""")]
    [InlineData("""{ "kind": "youtube#videoListResponse", "items": [] }""")]
    [Trait("Spec", "SPEC-0038:IT-01")]
    public async Task Resposta_boa_sem_nenhum_video_tira_do_ar_as_pedidas(string body)
    {
        using var youtube = new ScriptedYouTube().AnswersVideos(body);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(TwoSongs);

        (await factory.CheckCatalogAsync()).Should().Be("Conferidas 2: 2 saíram, 0 voltaram, 0 mudaram.");

        (await factory.SearchAsync(rock, "Evidências")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "Boate Azul")).Should().BeEmpty();
    }
}
