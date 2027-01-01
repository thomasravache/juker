using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>As sugestões do bar: o que o cliente pode pedir da playlist da casa (SPEC-0055, seção 6).</summary>
[Trait("Category", "Integration")]
[Trait("Spec", "SPEC-0055:IT-03")]
public sealed class SuggestTests(PostgresFixture db)
{
    [Fact]
    public async Task Sem_karaoke_a_sugestao_e_so_o_clipe_e_a_playlist_da_casa_continua_inteira()
    {
        // Dado uma playlist da casa com 1 karaokê e 1 clipe, nesta ordem, em dois bares
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        foreach (var venue in new[] { rock, samba })
        {
            await factory.ImportAsync(CatalogShortcuts.Sheet(Song("Boemia", 1, "karaoke"), Song("Aquarela", 2)), venue.Slug);
        }

        // Com karaokê, os dois, ou só o karaokê
        (await factory.SuggestTitlesAsync(rock)).Should().Equal("Boemia", "Aquarela");
        (await factory.SuggestTitlesAsync(rock, karaokeOnly: true)).Should().Equal("Boemia");

        // Quando o rock desliga, então lá sobra o clipe, e a playlist que a TV usa é a mesma
        await factory.SetVenueKaraokeAsync(rock, karaoke: false);
        (await factory.SuggestTitlesAsync(rock)).Should().Equal("Aquarela");
        (await factory.SuggestTitlesAsync(rock, karaokeOnly: true)).Should().BeEmpty();
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Boemia", "Aquarela");
        (await factory.SuggestTitlesAsync(samba)).Should().Equal("Boemia", "Aquarela");

        // E, ligado de novo, tudo volta
        await factory.SetVenueKaraokeAsync(rock, karaoke: true);
        (await factory.SuggestTitlesAsync(rock)).Should().Equal("Boemia", "Aquarela");
    }

    [Fact]
    public async Task Vem_as_20_primeiras_que_cabem_na_duracao_maxima()
    {
        // Dado 25 músicas da casa, a 3ª um segundo acima dos 10 minutos e a 4ª com os 10 minutos certos
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(
            CatalogShortcuts.Sheet([.. Enumerable.Range(1, 25).Select(number => Song(TitleOf(number), number, duration: DurationOf(number)))]),
            rock.Slug);

        (await factory.SuggestTitlesAsync(rock)).Should().Equal(Enumerable.Range(1, 21).Except([3]).Select(TitleOf));
        (await factory.PlaylistTitlesAsync(rock)).Should().HaveCount(25);

        static string TitleOf(int number) => $"Música {number:D2}";
        static string DurationOf(int number) => number switch { 3 => "10:01", 4 => "10:00", _ => "3:00" };
    }

    [Fact]
    public async Task A_vetada_a_que_nao_toca_e_a_que_nao_e_da_casa_ficam_de_fora()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(
            CatalogShortcuts.Sheet(Song("Vetada", 1), Song("Parada", 2), Song("Aquarela", 3), Song("Avulsa", 4, isHouse: false)), rock.Slug);
        await factory.SetBannedAsync(rock, await IdOfAsync(factory, rock, "Vetada"), banned: true);
        await factory.MarkUnplayableAsync(await IdOfAsync(factory, rock, "Parada"));

        (await factory.SuggestTitlesAsync(rock)).Should().Equal("Aquarela");
    }

    private static async Task<Guid> IdOfAsync(JukerApiFactory factory, VenueInfo venue, string title) =>
        (await factory.SearchByTitleAsync(venue, title)).MediaId;

    private static string Song(string title, int number, string kind = "clipe", string duration = "3:00", bool isHouse = true) =>
        $"{title};Banda Juker;{kind};juker{number:D6};{duration};{(isHouse ? "sim" : "")}";
}
