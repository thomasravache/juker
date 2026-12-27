using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A conferência diária em quatro dias seguidos: o que some, o que muda e o que volta (SPEC-0038).</summary>
[Trait("Category", "Integration")]
public sealed class DailyCheckTests(PostgresFixture db)
{
    private const string Intruder = "confereZ999";

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-01")]
    public async Task O_que_saiu_some_o_que_mudou_se_atualiza_e_o_que_voltou_toca_no_mesmo_lugar()
    {
        // Dado as seis músicas na playlist da casa, a primeira com o título corrigido na planilha
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseRecordings(youtube, "check-dias");
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CheckShortcuts.SixSongs, "rock");
        var imported = await factory.HouseByCodeAsync(rock);

        // Quando a tarefa roda 10 horas depois, então nada é perguntado
        await factory.RunJobsAfterAsync(TimeSpan.FromHours(10));
        youtube.Requests.Should().BeEmpty();

        // No dia seguinte vêm as seis boas, e nada muda, nem o título corrigido. Rodar de novo não pergunta outra vez
        await factory.RunJobsAfterAsync(TimeSpan.FromHours(14));
        await factory.RunDailyJobsAsync();
        youtube.AskedCodes().Should().Equal(CheckShortcuts.SixCodes);
        (await factory.HouseByCodeAsync(rock)).Should().Equal(imported);

        // No terceiro dia, uma mudou, uma sumiu, três não passam no filtro, e a corrigida mudou de título no YouTube
        await factory.RunJobsAfterAsync(Day);
        youtube.AskedCodes().Should().Equal(CheckShortcuts.SixCodes, CheckShortcuts.SixCodes);
        var corrected = imported["confereA001"] with { Artist = "Canal Oficial da Dupla", Duration = new TimeSpan(0, 4, 40) };
        var renamed = imported["confereB001"] with { Title = "Nome Novo", Artist = "Canal Novo", Duration = new TimeSpan(0, 4, 2) };
        (await factory.SearchAsync(rock, "Nome Novo")).Should().Equal(renamed);
        (await factory.SearchAsync(rock, "Evidências")).Should().Equal(corrected);
        (await factory.GetPlaylistAsync(rock)).Should().Equal(corrected, renamed);
        await ShouldBeOffAsync(factory, rock, imported, "confereC001", "confereD001", "confereE001", "confereF001");

        // E o vídeo que ninguém pediu não existe
        (await factory.SearchAsync(rock, "Vídeo Intruso")).Should().BeEmpty();
        (await factory.ReadDatabaseAsync()).Should().NotContain(row => row.Contains(Intruder, StringComparison.Ordinal));

        // No quarto dia, as fora do ar são pedidas primeiro, e a que voltou toca no lugar dela
        await factory.RunJobsAfterAsync(Day);
        youtube.AskedCodes().Should().HaveCount(3);
        youtube.AskedCodes()[2].Should().Be("confereC001,confereD001,confereE001,confereF001,confereA001,confereB001");
        (await factory.GetPlaylistAsync(rock)).Should().Equal(corrected, renamed, imported["confereD001"]);
        (await factory.SearchTitlesAsync(rock, "Pense em Mim")).Should().Equal("Pense em Mim");
        await ShouldBeOffAsync(factory, rock, imported, "confereC001", "confereE001", "confereF001");
    }

    // Fora da busca, e ainda dá para achá-la pelo ID, com os dados que tinha.
    private static async Task ShouldBeOffAsync(
        JukerApiFactory factory, VenueInfo venue, IReadOnlyDictionary<string, MediaItem> imported, params string[] codes)
    {
        foreach (var song in codes.Select(code => imported[code]))
        {
            (await factory.SearchAsync(venue, song.Title)).Should().BeEmpty("{0} saiu do ar", song.Title);
            (await factory.FindSongAsync(venue, song.MediaId)).Should().Be(song with { Playable = false });
        }
    }
}
