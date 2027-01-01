using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>Os dublês num bar sem karaokê respondem como os módulos (SPEC-0055, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class FakeKaraokeTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0055:IT-01")]
    public async Task FakeVenues_desliga_o_karaoke_so_deste_bar()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var before = await host.Venues.GetRulesAsync(host.Venue, ct);

        await TurnOffAsync(host, ct);

        (await host.Venues.GetRulesAsync(host.Venue, ct)).Should().Be(before with { Karaoke = false });
        (await host.Venues.GetRulesAsync(host.OtherVenue, ct)).Karaoke.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-02")]
    public async Task FakeCatalog_sem_karaoke_nao_acha_a_versao_karaoke_e_diz_que_ela_nao_toca()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado a mesma canção nas duas versões
        await using var host = new FakesHost(db);
        var clip = host.AddSong("Canção");
        var karaoke = host.AddSong("Canção (Karaokê)", MediaKind.Karaoke);

        // Quando este bar desliga o karaokê
        await TurnOffAsync(host, ct);

        // Então aqui só o clipe pode ser pedido, e no outro bar nada mudou
        (await host.Catalog.SearchAsync(host.Venue, "Canção", karaokeOnly: false, countMiss: true, ct)).Should().Equal(clip);
        (await host.Catalog.FindAsync(host.Venue, karaoke.MediaId, ct)).Should().Be(karaoke with { Playable = false });
        (await host.Catalog.FindAsync(host.Venue, clip.MediaId, ct)).Should().Be(clip);
        (await host.Catalog.SearchAsync(host.OtherVenue, "Canção", karaokeOnly: false, countMiss: true, ct)).Should().Equal(clip, karaoke);
        (await host.Catalog.FindAsync(host.OtherVenue, karaoke.MediaId, ct)).Should().Be(karaoke);
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-02")]
    public async Task FakeExternalCatalog_sem_karaoke_nao_lista_a_versao_karaoke_na_busca_comum()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado um texto que acha a versão karaokê entre dois clipes
        await using var host = new FakesHost(db);
        var (first, karaoke, last) = (host.AddSong("Primeira"), host.AddSong("Karaokê", MediaKind.Karaoke), host.AddSong("Última"));
        host.Externals.SetResults("canção", first, karaoke, last);

        // Quando este bar desliga o karaokê
        await TurnOffAsync(host, ct);

        // Então aqui a busca comum só tem os clipes, e no outro bar nada mudou
        (await host.Externals.SearchAsync(host.Guest(12), "canção", karaoke: false, ct)).Value.Items.Should().Equal(first, last);
        (await host.Externals.SearchAsync(host.Guest(12, host.OtherVenue), "canção", karaoke: false, ct)).Value.Items
            .Should().Equal(first, karaoke, last);
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-02")]
    public async Task FakeExternalCatalog_sem_karaoke_nao_lista_nada_da_busca_de_karaoke_ja_feita()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma busca de karaokê que achou uma versão karaokê e um vídeo que ninguém pediu
        await using var host = new FakesHost(db);
        var (karaoke, found) = (host.AddSong("Karaokê", MediaKind.Karaoke), host.AddSong("Achada", MediaKind.Other));
        host.Externals.SetResults("cantar", karaoke, found);
        var guest = host.Guest(12);
        var made = (await host.Externals.SearchAsync(guest, "cantar", karaoke: true, ct)).Value;
        made.Items.Should().Equal(karaoke, found);

        // Quando este bar desliga o karaokê, então ela ainda existe, sem nenhum dos dois
        await TurnOffAsync(host, ct);
        (await host.Externals.FindSearchAsync(guest, made.SearchId, ct))!.Items.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0055:IT-03")]
    public async Task FakeCatalog_sugere_da_playlist_da_casa_so_o_que_o_cliente_pode_pedir()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma playlist da casa com um clipe, um karaokê e um vetado
        await using var host = new FakesHost(db);
        var clip = host.AddSong("Clipe");
        var karaoke = host.AddSong("Karaokê", MediaKind.Karaoke);
        var banned = host.AddSong("Vetada");
        host.AddSong("Fora da playlist");
        host.Catalog.SetHousePlaylist(host.Venue, karaoke.ExternalId, banned.ExternalId, clip.ExternalId);
        await host.Catalog.SetBannedAsync(host.Venue, banned.MediaId, banned: true, ct);

        // Com karaokê, vêm os dois que tocam, na ordem do bar, ou só o karaokê
        (await host.Catalog.SuggestAsync(host.Venue, karaokeOnly: false, ct)).Should().Equal(karaoke, clip);
        (await host.Catalog.SuggestAsync(host.Venue, karaokeOnly: true, ct)).Should().Equal(karaoke);

        // Sem ele, só o clipe, e a playlist que a TV usa continua inteira
        await TurnOffAsync(host, ct);
        (await host.Catalog.SuggestAsync(host.Venue, karaokeOnly: false, ct)).Should().Equal(clip);
        (await host.Catalog.GetHousePlaylistAsync(host.Venue, ct)).Should().Equal(karaoke, clip);
    }

    private static async Task TurnOffAsync(FakesHost host, CancellationToken cancellationToken)
    {
        var settings = new VenueSettings
        {
            Name = "Bar de Teste",
            ComandaMin = 1,
            ComandaMax = 300,
            MaxPendingPerComanda = 3,
            MaxVideoMinutes = 10,
            RepeatMinutes = 60,
            VotesToRemove = 5,
            ExternalSearchesPerComanda = 5,
            Karaoke = false,
            Genres = Genres.None,
            ExternalSongsOfAnyGenre = false,
        };
        (await host.Venues.UpdateAsync(new StaffIdentity(Guid.NewGuid(), host.Venue, "Ana"), settings, cancellationToken)).Error.Should().BeNull();
    }
}
