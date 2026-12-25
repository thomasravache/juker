using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class AvailabilityTests(PostgresFixture db)
{
    private const string First = "Abertura";
    private const string Middle = "Recheio";
    private const string Long = "Maratona";

    [Fact]
    [Trait("Spec", "SPEC-0015:IT-06")]
    public async Task Veto_vale_so_no_bar_e_video_fora_do_ar_vale_em_todos()
    {
        // Dado os dois bares com as mesmas três músicas da casa, a última de 12 minutos
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        var sheet = CatalogShortcuts.Sheet(
            $"{First};Banda;clipe;aaaaaaaaaa1;4:00;sim",
            $"{Middle};Banda;clipe;aaaaaaaaaa2;4:00;sim",
            $"{Long};Banda;clipe;aaaaaaaaaa3;12:00;sim");
        await factory.ImportAsync(sheet, "rock");
        await factory.ImportAsync(sheet, "samba");
        var songs = await factory.GetPlaylistAsync(rock);
        songs.Select(song => song.Title).Should().Equal(First, Middle, Long);

        // Quando o Rock veta a do meio duas vezes, então ela some de lá, e só de lá
        await BanInRockAsync(factory, rock, samba, songs[1].MediaId);

        // E liberada, volta ao mesmo lugar
        await factory.SetBannedAsync(rock, songs[1].MediaId, banned: false);
        await factory.SetBannedAsync(rock, songs[1].MediaId, banned: false);
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal(First, Middle, Long);
        (await factory.SearchTitlesAsync(rock, Middle)).Should().Equal(Middle);

        // Quando a primeira não toca mais, então some dos dois bares, e ainda dá para achá-la pelo ID
        await factory.MarkUnplayableAsync(songs[0].MediaId);
        await factory.MarkUnplayableAsync(songs[0].MediaId);
        foreach (var venue in new[] { rock, samba })
        {
            (await factory.PlaylistTitlesAsync(venue)).Should().Equal(Middle, Long);
            (await factory.SearchAsync(venue, First)).Should().BeEmpty();
            (await factory.FindSongAsync(venue, songs[0].MediaId)).Should().Be(songs[0] with { Playable = false });
        }

        // E a de 12 minutos, longa demais para a busca do Rock, continua na playlist dele e toca
        (await factory.SearchAsync(rock, Long)).Should().BeEmpty();
        (await factory.SearchTitlesAsync(samba, Long)).Should().Equal(Long);
        (await factory.FindSongAsync(rock, songs[2].MediaId)).Should().Be(songs[2]);

        await UseUnknownSongAsync(factory, rock);
    }

    private static async Task BanInRockAsync(JukerApiFactory factory, VenueInfo rock, VenueInfo samba, Guid middle)
    {
        await factory.SetBannedAsync(rock, middle, banned: true);
        await factory.SetBannedAsync(rock, middle, banned: true);

        (await factory.PlaylistTitlesAsync(rock)).Should().Equal(First, Long);
        (await factory.SearchAsync(rock, Middle)).Should().BeEmpty();
        (await factory.FindSongAsync(rock, middle))!.Playable.Should().BeFalse();

        (await factory.PlaylistTitlesAsync(samba)).Should().Equal(First, Middle, Long);
        (await factory.SearchTitlesAsync(samba, Middle)).Should().Equal(Middle);
        (await factory.FindSongAsync(samba, middle))!.Playable.Should().BeTrue();
    }

    private static async Task UseUnknownSongAsync(JukerApiFactory factory, VenueInfo rock)
    {
        var unknown = Guid.NewGuid();
        var database = await factory.ReadDatabaseAsync();

        (await factory.FindSongAsync(rock, unknown)).Should().BeNull();
        await factory.MarkUnplayableAsync(unknown);
        await factory.SetBannedAsync(rock, unknown, banned: true);
        await factory.SetBannedAsync(rock, unknown, banned: false);

        (await factory.ReadDatabaseAsync()).Should().Equal(database);
    }
}
