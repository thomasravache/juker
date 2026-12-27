using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A música que falhou na TV e que o YouTube diz estar boa (SPEC-0038).</summary>
[Trait("Category", "Integration")]
public sealed class TvFailureCheckTests(PostgresFixture db)
{
    private const string Song = "Tente Outra Vez";

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-02")]
    public async Task Volta_depois_da_primeira_falha_e_depois_da_segunda_so_com_outra_importacao()
    {
        var sheet = CatalogShortcuts.Sheet($"{Song};Canal do Raul;clipe;confereG001;4:20;sim");
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseRecordings(youtube, "check-tv");
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(sheet, "rock");
        var song = (await factory.SearchByTitleAsync(rock, Song)).MediaId;

        // Quando a TV a tira do ar, com o aviso repetido, então ela volta no dia seguinte: foi uma falha só
        await factory.MarkUnplayableAsync(song);
        await factory.MarkUnplayableAsync(song);
        await ShouldPlayAsync(false);
        await factory.RunJobsAfterAsync(Day);
        await ShouldPlayAsync(true);

        // Quando ela falha de novo, então continua fora depois de mais duas tarefas, que perguntaram por ela
        await factory.MarkUnplayableAsync(song);
        await factory.RunJobsAfterAsync(Day);
        await ShouldPlayAsync(false);
        await factory.RunJobsAfterAsync(Day);
        await ShouldPlayAsync(false);
        youtube.AskedCodes().Should().Equal("confereG001", "confereG001", "confereG001");

        // Quando é importada outra vez, então toca, e a conta recomeça: depois de uma falha, volta no dia seguinte
        await factory.ImportAsync(sheet, "rock");
        await ShouldPlayAsync(true);
        await factory.MarkUnplayableAsync(song);
        await ShouldPlayAsync(false);
        await factory.RunJobsAfterAsync(Day);
        await ShouldPlayAsync(true);

        async Task ShouldPlayAsync(bool plays)
        {
            string[] expected = plays ? [Song] : [];
            (await factory.SearchTitlesAsync(rock, Song)).Should().Equal(expected);
            (await factory.PlaylistTitlesAsync(rock)).Should().Equal(expected);
        }
    }
}
