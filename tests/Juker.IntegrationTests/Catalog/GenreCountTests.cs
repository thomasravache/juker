using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Quantas músicas do catálogo o bar tem em cada gênero (SPEC-0057, seção 6).</summary>
[Trait("Category", "Integration")]
[Trait("Spec", "SPEC-0057:IT-04")]
public sealed class GenreCountTests(PostgresFixture db)
{
    [Fact]
    public async Task A_de_dois_generos_conta_nos_dois_e_a_vetada_e_a_fora_do_ar_em_nenhum()
    {
        // Dado dois bares com o mesmo catálogo: duas músicas vetadas no Rock e duas fora do ar
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        await factory.ImportAsync(GenreShortcuts.Sheet(
            "Trovoada;Banda Juker;clipe;contarock01;3:00;;rock",
            "Purpurina;Dupla Juker;clipe;contarock02;3:00;;rock,pop",
            "Relâmpago;Banda Juker;clipe;contarock03;3:00;;rock",
            "Batucada;Roda Juker;clipe;contasamba1;3:00;;samba",
            "Batucada (Karaokê);Canal Juker;karaoke;contasamba2;3:00;;samba",
            "Cavaquinho;Roda Juker;clipe;contasamba3;3:00;;samba",
            "Mormaço;Trio Juker;clipe;contavazio1;3:00;;",
            "Neblina;Trio Juker;clipe;contavazio2;3:00;;",
            "Sereno;Trio Juker;clipe;contavazio3;3:00;;",
            "Orvalho;Trio Juker;clipe;contavazio4;3:00;;"));
        await factory.SetBannedAsync(rock, await IdOfAsync(factory, rock, "Cavaquinho"), banned: true);
        await factory.SetBannedAsync(rock, await IdOfAsync(factory, rock, "Sereno"), banned: true);
        await factory.MarkUnplayableAsync(await IdOfAsync(factory, rock, "Relâmpago"));
        await factory.MarkUnplayableAsync(await IdOfAsync(factory, rock, "Orvalho"));

        // Então cada bar conta as que tocam nele
        await ShouldCountAsync(factory, rock, withoutGenre: 2, (Genres.Rock, 2), (Genres.Pop, 1), (Genres.Samba, 2));
        await ShouldCountAsync(factory, samba, withoutGenre: 3, (Genres.Rock, 2), (Genres.Pop, 1), (Genres.Samba, 3));

        // E o gênero que o bar escolheu não muda a conta: é por ela que a equipe escolhe
        await factory.SetVenueGenresAsync(rock, Genres.Gospel);
        await ShouldCountAsync(factory, rock, withoutGenre: 2, (Genres.Rock, 2), (Genres.Pop, 1), (Genres.Samba, 2));

        // E a que sai do veto volta a contar
        await factory.SetBannedAsync(rock, await IdOfAsync(factory, samba, "Cavaquinho"), banned: false);
        await ShouldCountAsync(factory, rock, withoutGenre: 2, (Genres.Rock, 2), (Genres.Pop, 1), (Genres.Samba, 3));
    }

    [Fact]
    public async Task Cada_um_dos_14_generos_conta_as_suas()
    {
        // Dado 1 música do primeiro gênero da lista, 2 do segundo, e assim até 14 do último
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var slugs = GenreList.All.SelectMany((genre, index) => Enumerable.Repeat(genre.Slug, index + 1));
        await factory.ImportAsync(GenreShortcuts.Sheet(
            [.. slugs.Select((slug, index) => $"Música {index + 1};Banda Juker;clipe;conta{index:D6};3:00;;{slug}")]));

        await ShouldCountAsync(factory, rock, withoutGenre: 0, [.. GenreList.All.Select((genre, index) => (genre.Genre, index + 1))]);
    }

    [Fact]
    public async Task Catalogo_vazio_da_os_14_com_zero()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        await ShouldCountAsync(factory, rock, withoutGenre: 0);
    }

    [Fact]
    public async Task Musica_de_fora_nao_entra_na_conta()
    {
        // Dado uma música importada sem gênero e duas que uma busca no YouTube trouxe
        using var youtube = new ScriptedYouTube()
            .Finds("Zabumba", new FakeVideo("zabumba0001", "Zabumba Um"), new FakeVideo("zabumba0002", "Zabumba Dois"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(GenreShortcuts.Sheet("Mormaço;Trio Juker;clipe;contavazio1;3:00;;"));
        (await factory.FindOutsideAsync(rock, comanda: 12, "Zabumba")).Items.Should().HaveCount(2);

        await ShouldCountAsync(factory, rock, withoutGenre: 1);
    }

    /// <summary>A resposta tem os 14 gêneros: estes com estes números, e os outros com 0.</summary>
    private static async Task ShouldCountAsync(
        JukerApiFactory factory, VenueInfo venue, int withoutGenre, params (Genres Genre, int Songs)[] expected)
    {
        var counts = await factory.CountByGenreAsync(venue);
        counts.Songs.Should().HaveCount(14);
        counts.Songs.Keys.Should().BeEquivalentTo(GenreList.All.Select(genre => genre.Genre));
        counts.Songs.Where(count => count.Value != 0).Select(count => (count.Key, count.Value))
            .Should().BeEquivalentTo(expected, "é a conta do {0}", venue.Name);
        counts.WithoutGenre.Should().Be(withoutGenre, "é a conta do {0}", venue.Name);
    }

    private static async Task<Guid> IdOfAsync(JukerApiFactory factory, VenueInfo venue, string title) =>
        (await factory.SearchByTitleAsync(venue, title)).MediaId;
}
