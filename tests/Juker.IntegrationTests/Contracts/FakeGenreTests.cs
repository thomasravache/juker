using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>Os dublês num bar que escolheu gêneros respondem como os módulos (SPEC-0057, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class FakeGenreTests(PostgresFixture db)
{
    private const string Link = "https://youtu.be/dublelink01";

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-01")]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task FakeCatalog_so_acha_e_so_deixa_pedir_o_que_tem_um_genero_do_bar()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado um samba, um rock, uma que é dos dois e uma sem gênero
        await using var host = new FakesHost(db);
        var samba = host.AddSong("Canção de Samba", Genres.Samba);
        var rock = host.AddSong("Canção de Rock", Genres.Rock);
        var both = host.AddSong("Canção dos Dois", Genres.Samba | Genres.Rock);
        var without = host.AddSong("Canção Solta");

        // Quando este bar escolhe rock e pop
        await ChooseAsync(host, Genres.Rock | Genres.Pop);

        // Então aqui só as de rock podem ser pedidas
        (await host.Catalog.SearchAsync(host.Venue, "Canção", karaokeOnly: false, countMiss: true, ct)).Should().Equal(rock, both);
        (await host.Catalog.FindAsync(host.Venue, rock.MediaId, ct)).Should().Be(rock);
        (await host.Catalog.FindAsync(host.Venue, both.MediaId, ct)).Should().Be(both);
        (await host.Catalog.FindAsync(host.Venue, samba.MediaId, ct)).Should().Be(samba with { Playable = false });
        (await host.Catalog.FindAsync(host.Venue, without.MediaId, ct)).Should().Be(without with { Playable = false });

        // E no outro bar nada mudou
        (await host.Catalog.SearchAsync(host.OtherVenue, "Canção", karaokeOnly: false, countMiss: true, ct))
            .Should().Equal(samba, rock, both, without);
        (await host.Catalog.FindAsync(host.OtherVenue, samba.MediaId, ct)).Should().Be(samba);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-03")]
    public async Task FakeCatalog_sugere_so_os_generos_do_bar_e_a_playlist_da_casa_continua_inteira()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma playlist da casa com um samba e um rock
        await using var host = new FakesHost(db);
        var (samba, rock) = (host.AddSong("Samba", Genres.Samba), host.AddSong("Rock", Genres.Rock));
        host.Catalog.SetHousePlaylist(host.Venue, samba.ExternalId, rock.ExternalId);

        await ChooseAsync(host, Genres.Rock);

        (await host.Catalog.SuggestAsync(host.Venue, karaokeOnly: false, ct)).Should().Equal(rock);
        (await host.Catalog.GetHousePlaylistAsync(host.Venue, ct)).Should().Equal(samba, rock);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-04")]
    public async Task FakeCatalog_conta_em_cada_genero_as_importadas_que_tocam_no_bar()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma que tem dois gêneros, uma sem gênero, uma de fora, uma vetada aqui e uma fora do ar
        await using var host = new FakesHost(db);
        host.AddSong("Trovoada", Genres.Rock);
        host.AddSong("Purpurina", Genres.Rock | Genres.Pop);
        host.AddSong("Mormaço");
        host.AddExternalSong("Zabumba");
        await host.Catalog.SetBannedAsync(host.Venue, host.AddSong("Batucada", Genres.Samba).MediaId, banned: true, ct);
        await host.Catalog.MarkUnplayableAsync(host.AddSong("Relâmpago", Genres.Rock).MediaId, ct);

        await ShouldCountAsync(host, host.Venue, (Genres.Rock, 2), (Genres.Pop, 1));
        await ShouldCountAsync(host, host.OtherVenue, (Genres.Rock, 2), (Genres.Pop, 1), (Genres.Samba, 1));
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task FakeExternalCatalog_num_bar_com_generos_so_funciona_se_ele_aceita_os_de_qualquer_genero()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma busca já feita e um link, cada um com um vídeo que ninguém importou
        await using var host = new FakesHost(db);
        var (found, linked) = (host.AddExternalSong("Achada"), host.AddExternalSong("Do Link"));
        host.Externals.SetResults("canção", found);
        host.Externals.SetLink(Link, linked);
        var guest = host.Guest(12);
        var made = (await host.Externals.SearchAsync(guest, "canção", karaoke: false, ct)).Value;

        // Quando este bar escolhe rock, então nada de fora entra nele, nem pela página de resultados que já estava aberta
        await ChooseAsync(host, Genres.Rock);
        (await host.Externals.IsEnabledAsync(host.Venue, ct)).Should().BeFalse();
        (await host.Externals.SearchAsync(guest, "canção", karaoke: false, ct)).Error!.Code.Should().Be("EXTERNAL_OFF");
        (await host.Externals.AddByLinkAsync(guest, Link, ct)).Error!.Code.Should().Be("EXTERNAL_OFF");
        (await host.Externals.FindSearchAsync(guest, made.SearchId, ct)).Should().BeNull();
        (await host.Catalog.FindAsync(host.Venue, found.MediaId, ct)).Should().Be(found with { Playable = false });

        // E no outro bar nada mudou
        (await host.Externals.IsEnabledAsync(host.OtherVenue, ct)).Should().BeTrue();
        (await host.Catalog.FindAsync(host.OtherVenue, found.MediaId, ct)).Should().Be(found);

        // Quando ele aceita os de qualquer gênero, então tudo volta
        await ChooseAsync(host, Genres.Rock, ofAnyGenre: true);
        (await host.Externals.IsEnabledAsync(host.Venue, ct)).Should().BeTrue();
        (await host.Externals.FindSearchAsync(guest, made.SearchId, ct))!.Items.Should().Equal(found);
        (await host.Externals.AddByLinkAsync(guest, Link, ct)).Value.Should().Be(linked);
        (await host.Catalog.FindAsync(host.Venue, found.MediaId, ct)).Should().Be(found);

        // E a caixa do painel continua mandando
        await host.Externals.SetEnabledAsync(host.Venue, enabled: false, ct);
        (await host.Externals.IsEnabledAsync(host.Venue, ct)).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task FakeExternalCatalog_deixa_de_fora_a_do_catalogo_que_o_bar_nao_toca(bool karaoke)
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado um texto que acha três músicas do catálogo, uma já pedida por link e uma que o catálogo nem conhece
        await using var host = new FakesHost(db);
        var (samba, without, rock) = (host.AddSong("Samba", Genres.Samba), host.AddSong("Solta"), host.AddSong("Rock", Genres.Rock));
        var (known, unknown) = (host.AddExternalSong("De Fora"), FakesHost.NewSong("Nova", MediaKind.Other));
        host.Externals.SetResults("canção", samba, known, without, rock, unknown);
        host.Externals.SetLink(Link, samba);

        await ChooseAsync(host, Genres.Rock, ofAnyGenre: true);

        // Então a do catálogo segue o gênero dela, também pelo link
        (await host.Externals.SearchAsync(host.Guest(12), "canção", karaoke, ct)).Value.Items.Should().Equal(known, rock, unknown);
        var refused = (await host.Externals.AddByLinkAsync(host.Guest(12), Link, ct)).Error!;
        (refused.Code, refused.Message).Should().Be(("MEDIA_UNAVAILABLE", "Essa música não está disponível agora."));

        // E no outro bar, que toca de tudo, vêm as cinco
        (await host.Externals.SearchAsync(host.Guest(12, host.OtherVenue), "canção", karaoke, ct)).Value.Items
            .Should().Equal(samba, known, without, rock, unknown);
    }

    /// <summary>As regras deste bar com estes gêneros, e as outras como estavam.</summary>
    private static async Task ChooseAsync(FakesHost host, Genres genres, bool ofAnyGenre = false)
    {
        var ct = TestContext.Current.CancellationToken;
        var rules = await host.Venues.GetRulesAsync(host.Venue, ct);
        host.Venues.Add(
            (await host.Venues.FindAsync(host.Venue, ct))!, rules with { Genres = genres, ExternalSongsOfAnyGenre = ofAnyGenre });
    }

    /// <summary>A resposta tem os 14 gêneros: estes com estes números, os outros com 0, e uma música sem gênero.</summary>
    private static async Task ShouldCountAsync(FakesHost host, VenueId venue, params (Genres Genre, int Songs)[] expected)
    {
        var counts = await host.Catalog.CountByGenreAsync(venue, TestContext.Current.CancellationToken);
        counts.Songs.Keys.Should().BeEquivalentTo(GenreList.All.Select(genre => genre.Genre));
        counts.Songs.Where(count => count.Value != 0).Select(count => (count.Key, count.Value)).Should().BeEquivalentTo(expected);
        counts.WithoutGenre.Should().Be(1);
    }
}
