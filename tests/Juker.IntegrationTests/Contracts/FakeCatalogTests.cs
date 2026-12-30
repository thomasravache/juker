using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>O catálogo de mentira: o que toca, o que foi vetado e a busca.</summary>
[Trait("Category", "Integration")]
public sealed class FakeCatalogTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Musica_que_nao_toca_mais_sai_da_busca_e_das_playlists_de_todos_os_bares()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado duas músicas na playlist da casa dos dois bares
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Canção Um", "Canção Dois");
        foreach (var venue in new[] { host.Venue, host.OtherVenue })
        {
            host.Catalog.SetHousePlaylist(venue, songs[0].ExternalId, songs[1].ExternalId);
        }

        // Quando a primeira deixa de tocar (e uma que não existe também)
        await host.Catalog.MarkUnplayableAsync(songs[0].MediaId, cancellationToken);
        await host.Catalog.MarkUnplayableAsync(Guid.NewGuid(), cancellationToken);

        // Então ela some da busca e da playlist nos dois, e quem a procura pelo código vê que não toca
        foreach (var venue in new[] { host.Venue, host.OtherVenue })
        {
            (await host.Catalog.SearchAsync(venue, "Canção", karaokeOnly: false, countMiss: true, cancellationToken)).Should().Equal(songs[1]);
            (await host.Catalog.GetHousePlaylistAsync(venue, cancellationToken)).Should().Equal(songs[1]);
            (await host.Catalog.FindAsync(venue, songs[0].MediaId, cancellationToken))!.Playable.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Veto_vale_so_neste_bar_e_importar_de_novo_nao_o_desfaz()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma música na playlist da casa dos dois bares
        await using var host = new FakesHost(db);
        var song = host.AddSong("Canção");
        host.Catalog.SetHousePlaylist(host.Venue, song.ExternalId);
        host.Catalog.SetHousePlaylist(host.OtherVenue, song.ExternalId);

        // Quando este bar a veta e ela é acrescentada de novo ao catálogo
        await host.Catalog.SetBannedAsync(host.Venue, song.MediaId, banned: true, cancellationToken);
        host.Catalog.Add(song);

        // Então ela some só deste bar
        (await host.Catalog.SearchAsync(host.Venue, "Canção", karaokeOnly: false, countMiss: true, cancellationToken)).Should().BeEmpty();
        (await host.Catalog.GetHousePlaylistAsync(host.Venue, cancellationToken)).Should().BeEmpty();
        (await host.Catalog.FindAsync(host.Venue, song.MediaId, cancellationToken))!.Playable.Should().BeFalse();
        (await host.Catalog.SearchAsync(host.OtherVenue, "Canção", karaokeOnly: false, countMiss: true, cancellationToken)).Should().Equal(song);
        (await host.Catalog.GetHousePlaylistAsync(host.OtherVenue, cancellationToken)).Should().Equal(song);

        // E quando ele a libera, então ela volta
        await host.Catalog.SetBannedAsync(host.Venue, song.MediaId, banned: false, cancellationToken);
        (await host.Catalog.SearchAsync(host.Venue, "Canção", karaokeOnly: false, countMiss: true, cancellationToken)).Should().Equal(song);
        (await host.Catalog.GetHousePlaylistAsync(host.Venue, cancellationToken)).Should().Equal(song);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Busca_pede_dois_caracteres_filtra_karaoke_e_traz_ate_vinte()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado 21 clipes e um karaokê com a mesma palavra no título
        await using var host = new FakesHost(db);
        host.AddSongs([.. Enumerable.Range(1, 21).Select(number => $"Canção {number}")]);
        var karaoke = host.AddSong("Canção para cantar", MediaKind.Karaoke);

        // Quando a busca tem um caractere, então volta vazia; com a palavra, traz 20; só karaokê, traz o karaokê
        (await host.Catalog.SearchAsync(host.Venue, "C", karaokeOnly: false, countMiss: true, cancellationToken)).Should().BeEmpty();
        (await host.Catalog.SearchAsync(host.Venue, "Canção", karaokeOnly: false, countMiss: true, cancellationToken)).Should().HaveCount(20);
        (await host.Catalog.SearchAsync(host.Venue, "Canção", karaokeOnly: true, countMiss: true, cancellationToken)).Should().Equal(karaoke);
    }
}
