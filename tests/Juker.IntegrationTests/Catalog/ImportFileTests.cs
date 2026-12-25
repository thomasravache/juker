using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class ImportFileTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0015:IT-01")]
    public async Task Planilha_importada_para_o_bar_vale_na_busca_e_vira_a_playlist_da_casa()
    {
        // Dado o Bar do Rock e o CSV de exemplo num arquivo
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        using var file = new SheetFile(CatalogShortcuts.Example);

        // Quando ele é importado
        var output = await factory.RunOkAsync("import-catalog", "--file", file.Path, "--venue", "rock");

        // Então a saída diz o que entrou, e a playlist fica na ordem do arquivo
        output.Should().Be("Importadas 5 músicas (5 novas, 0 atualizadas). Playlist da casa: 3.");
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Evidências", "Doce Menina; ao vivo", "Tempo Perdido");

        // E a busca acha as duas, com tudo o que as telas mostram
        var found = await factory.SearchAsync(rock, "evidencias");
        found.Select(song => song.Title).Should().Equal("Evidências", "Evidências (Karaokê)");
        (await factory.FindSongAsync(rock, found[0].MediaId)).Should().Be(new MediaItem
        {
            MediaId = found[0].MediaId,
            Provider = "youtube",
            ExternalId = "abcDEF123_-",
            Title = "Evidências",
            Artist = "Chitãozinho & Xororó",
            Kind = MediaKind.Clip,
            Duration = new TimeSpan(0, 4, 38),
            Thumbnail = new Uri("https://i.ytimg.com/vi_webp/abcDEF123_-/mqdefault.webp"),
            Playable = true,
        });
        found[0].MediaId.Should().NotBe(found[1].MediaId).And.NotBe(Guid.Empty);
    }
}
