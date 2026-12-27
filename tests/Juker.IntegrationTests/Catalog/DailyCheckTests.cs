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

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-01")]
    public async Task Importar_de_novo_esquece_o_ultimo_titulo_e_o_ultimo_canal()
    {
        // Dado uma música conferida, com o título e o artista iguais aos do YouTube
        var sheet = CatalogShortcuts.Sheet("Evidências;Canal;clipe;confereK001;4:00;sim");
        using var youtube = new ScriptedYouTube().Knows(new FakeVideo("confereK001", "Evidências") { Channel = "Canal", Duration = "PT4M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(sheet, "rock");
        await factory.CheckCatalogAsync();
        var imported = await factory.HouseByCodeAsync(rock);

        // Quando a mesma planilha é importada de novo, e só depois o YouTube muda o título e o canal
        await factory.ImportAsync(sheet, "rock");
        youtube.Knows(new FakeVideo("confereK001", "Evidências (Clipe Oficial)") { Channel = "Outro Canal", Duration = "PT4M" });

        // Então a planilha diferente do YouTube é correção, e fica
        (await factory.CheckCatalogAsync()).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 0 mudaram.");
        (await factory.HouseByCodeAsync(rock)).Should().Equal(imported);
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
