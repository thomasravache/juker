using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class ImportAgainTests(PostgresFixture db)
{
    // Como o Postgres escreve a hora da primeira importação e a da seguinte, uma hora depois.
    private const string FirstImport = "2030-01-01 12:00:00";
    private const string NextImport = "2030-01-01 13:00:00";

    [Fact]
    [Trait("Spec", "SPEC-0015:IT-02")]
    public async Task Importar_de_novo_atualiza_o_que_veio_e_so_troca_a_playlist_com_linha_da_casa()
    {
        // Dado o exemplo no Bar do Rock, com "Evidências" fora do ar e "Tempo Perdido" vetada
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Example, "rock");
        var original = (await factory.GetPlaylistAsync(rock)).ToDictionary(song => song.ExternalId, StringComparer.Ordinal);
        await factory.MarkUnplayableAsync(original["abcDEF123_-"].MediaId);
        await factory.SetBannedAsync(rock, original["tempoPerd1d"].MediaId, banned: true);
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Doce Menina; ao vivo");
        factory.Time.Advance(TimeSpan.FromHours(1));

        // Quando as quatro planilhas chegam uma depois da outra, então cada uma muda só o que é dela
        await UpdateWithoutVenueAsync(factory, rock, original["abcDEF123_-"].MediaId, original["tempoPerd1d"].MediaId);
        await AddWithoutHouseLineAsync(factory, rock);
        await ReplacePlaylistTwiceAsync(factory, rock, original["abcDEF123_-"].MediaId);
    }

    private static async Task UpdateWithoutVenueAsync(JukerApiFactory factory, VenueInfo rock, Guid evidencias, Guid tempoPerdido)
    {
        var output = await factory.ImportAsync(CatalogShortcuts.Sheet(
            "Evidências (Ao Vivo);Xororó;ao-vivo;abcDEF123_-;4:40;",
            "Tempo Perdido;Legião Urbana;letra;tempoPerd1d;5:02;"));

        output.Should().Be("Importadas 2 músicas (0 novas, 2 atualizadas).");

        // A primeira é a mesma música, com os dados novos, e voltou a tocar
        var updated = await factory.FindSongAsync(rock, evidencias);
        updated!.Title.Should().Be("Evidências (Ao Vivo)");
        updated.Artist.Should().Be("Xororó");
        updated.Kind.Should().Be(MediaKind.Live);
        updated.Duration.Should().Be(new TimeSpan(0, 4, 40));
        updated.Playable.Should().BeTrue();

        // A segunda continua vetada, e a playlist continua a mesma
        (await factory.FindSongAsync(rock, tempoPerdido))!.Playable.Should().BeFalse();
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Evidências (Ao Vivo)", "Doce Menina; ao vivo");

        // No banco, só as duas têm a hora nova
        var rows = await DatabaseRows.ReadAsync(factory);
        ImportedAt("abcDEF123_-").Should().Contain(NextImport);
        ImportedAt("tempoPerd1d").Should().Contain(NextImport);
        foreach (var untouched in new[] { "kar4OKEvid0", "doceMenina1", "backINblack" })
        {
            ImportedAt(untouched).Should().Contain(FirstImport).And.NotContain(NextImport);
        }

        string ImportedAt(string videoId) => rows.Should().ContainSingle(row => row.Mentions(videoId)).Subject.Text;
    }

    private static async Task AddWithoutHouseLineAsync(JukerApiFactory factory, VenueInfo rock)
    {
        var output = await factory.ImportAsync(CatalogShortcuts.Sheet("Boate Azul;Bruno & Marrone;clipe;boateAzul01;3:50;"), "rock");

        // O tamanho da playlist conta a vetada, que não aparece nela
        output.Should().Be("Importada 1 música (1 nova, 0 atualizadas). Playlist da casa: 3.");
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Evidências (Ao Vivo)", "Doce Menina; ao vivo");
        (await factory.SearchTitlesAsync(rock, "boate azul")).Should().Equal("Boate Azul");
    }

    private static async Task ReplacePlaylistTwiceAsync(JukerApiFactory factory, VenueInfo rock, Guid evidencias)
    {
        var sheet = CatalogShortcuts.Sheet(
            "Back In Black;AC/DC;clipe;backINblack;4:15;sim",
            "Evidências;Chitãozinho & Xororó;clipe;abcDEF123_-;4:38;sim");
        const string Imported = "Importadas 2 músicas (0 novas, 2 atualizadas). Playlist da casa: 2.";

        (await factory.ImportAsync(sheet, "rock")).Should().Be(Imported);
        var playlist = await factory.GetPlaylistAsync(rock);
        playlist.Select(song => song.Title).Should().Equal("Back In Black", "Evidências");
        playlist[1].MediaId.Should().Be(evidencias);

        // De novo, dá no mesmo: a mesma saída e as mesmas músicas
        (await factory.ImportAsync(sheet, "rock")).Should().Be(Imported);
        (await factory.GetPlaylistAsync(rock)).Should().Equal(playlist);
    }
}
