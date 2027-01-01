using AwesomeAssertions;
using Juker.IntegrationTests.Cli;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O catálogo de um bar que escolheu gêneros: a busca, as sugestões e a música pelo código (SPEC-0057, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VenueGenreTests(PostgresFixture db)
{
    private static readonly Song Rock = new("Trovoada", ["Trovoada", "Trovoada (Karaokê)"], ["Trovoada (Karaokê)"]);
    private static readonly Song Samba = new("Batucada", ["Batucada", "Batucada (Karaokê)"], ["Batucada (Karaokê)"]);
    private static readonly Song RockAndPop = new("Purpurina", ["Purpurina"], []);
    private static readonly Song Pop = new("Chiclete", ["Chiclete"], []);
    private static readonly Song WithoutGenre = new("Mormaço", ["Mormaço"], []);

    private static readonly Song[] Everything = [Rock, Samba, RockAndPop, Pop, WithoutGenre];

    // A mesma ordem da playlist da casa, para quem a importa num bar.
    private static readonly string[] Titles =
        ["Batucada", "Trovoada (Karaokê)", "Mormaço", "Batucada (Karaokê)", "Purpurina", "Chiclete", "Trovoada"];

    private static readonly string Sheet = GenreShortcuts.Sheet(
        "Batucada;Roda Juker;clipe;sambaclipe1;3:00;sim;samba",
        "Trovoada (Karaokê);Canal Juker;karaoke;rockkaraok1;3:00;sim;rock",
        "Mormaço;Trio Juker;clipe;semgenero01;3:00;sim;",
        "Batucada (Karaokê);Canal Juker;karaoke;sambakarao1;3:00;sim;samba",
        "Purpurina;Dupla Juker;clipe;rockepop001;3:00;sim;rock,pop",
        "Chiclete;Dupla Juker;clipe;sohpop00001;3:00;sim;pop",
        "Trovoada;Banda Juker;clipe;rockclipe01;3:00;sim;rock");

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-01")]
    public async Task Cada_bar_acha_so_o_que_toca_nele_e_sem_nenhum_genero_volta_a_achar_tudo()
    {
        // Dado dois bares com o mesmo catálogo, que nascem tocando de tudo
        await using var factory = new JukerApiFactory(db);
        var (rock, samba) = await OpenBarsAsync(factory);
        await ShouldFindOnlyAsync(factory, rock, Everything);

        // Quando o Rock passa a tocar só rock, então ele só acha o que tem rock, também no karaokê, e o Samba acha tudo
        await factory.SetVenueGenresAsync(rock, Genres.Rock);
        await ShouldFindOnlyAsync(factory, rock, Rock, RockAndPop);
        await ShouldFindOnlyAsync(factory, samba, Everything);

        // E aceitar o YouTube de qualquer gênero não abre o catálogo
        await factory.SetVenueGenresAsync(rock, Genres.Rock, externalSongsOfAnyGenre: true);
        await ShouldFindOnlyAsync(factory, rock, Rock, RockAndPop);

        // Quando a equipe desmarca tudo, então a busca seguinte já acha todos
        await factory.SetVenueGenresAsync(rock, Genres.None);
        await ShouldFindOnlyAsync(factory, rock, Everything);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-01")]
    public async Task Bar_de_dois_generos_acha_a_musica_que_tem_qualquer_um_dos_dois()
    {
        await using var factory = new JukerApiFactory(db);
        var (rock, _) = await OpenBarsAsync(factory);

        await factory.SetVenueGenresAsync(rock, Genres.Rock | Genres.Pop);

        await ShouldFindOnlyAsync(factory, rock, Rock, RockAndPop, Pop);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-01")]
    public async Task A_musica_do_bar_aparece_mesmo_com_mais_de_20_de_outro_genero_antes_dela()
    {
        // Dado 25 sambas que a busca põe antes do único rock com a mesma palavra
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(GenreShortcuts.Sheet(
        [
            .. Enumerable.Range(1, 25).Select(number => $"Serenata {number:D2};Roda Juker;clipe;serenata{number:D3};3:00;;samba"),
            "Serenata Zangada;Banda Juker;clipe;serenatarck;3:00;;rock",
        ]));
        (await factory.SearchTitlesAsync(rock, "serenata")).Should().HaveCount(20).And.NotContain("Serenata Zangada");

        // Quando o bar toca só rock, então os sambas não ocupam o lugar dele
        await factory.SetVenueGenresAsync(rock, Genres.Rock);

        (await factory.SearchTitlesAsync(rock, "serenata")).Should().Equal("Serenata Zangada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-01")]
    public async Task O_que_o_bar_nao_toca_entra_na_lista_do_que_procuraram_e_nao_acharam()
    {
        await using var factory = new JukerApiFactory(db);
        var (rock, samba) = await OpenBarsAsync(factory);
        await factory.SetVenueGenresAsync(rock, Genres.Rock);

        // Quando os dois bares procuram o samba, e o Rock também procura um rock
        (await factory.SearchAsync(rock, "Batucada")).Should().BeEmpty();
        (await factory.SearchAsync(samba, "Batucada")).Should().HaveCount(2);
        (await factory.SearchAsync(rock, "Trovoada")).Should().HaveCount(2);

        // Então só o samba, e só no Rock, conta como não achado
        var night = new DateOnly(2030, 1, 1);
        (await factory.ListSearchMissesAsync(rock, night)).Should().Equal(new SearchMiss("batucada", 1));
        (await factory.ListSearchMissesAsync(samba, night)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0057:IT-01")]
    public async Task A_musica_que_o_bar_nao_toca_nem_chega_a_ser_lida_do_banco(bool suggestions)
    {
        // Dado um samba que dá erro em quem o lê, porque o tipo dele no banco não existe
        await using var factory = new JukerApiFactory(db);
        var (rock, samba) = await OpenBarsAsync(factory);
        await factory.SetVenueGenresAsync(rock, Genres.Rock);
        await ModuleTables.ExecuteAsync(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!,
            "UPDATE catalog.media SET kind = 'inexistente' WHERE external_id = 'sambaclipe1'",
            TestContext.Current.CancellationToken);

        // Quando o bar que toca de tudo busca ou pede as sugestões, então dá o erro
        await FluentActions.Awaiting(() => ReadAsync(samba)).Should().ThrowAsync<InvalidOperationException>();

        // E no bar de rock não dá: o filtro roda no banco, que só entrega as dele
        (await ReadAsync(rock)).Should().BeEquivalentTo("Trovoada", "Trovoada (Karaokê)", "Purpurina");

        Task<IEnumerable<string>> ReadAsync(VenueInfo venue) =>
            suggestions ? factory.SuggestTitlesAsync(venue) : factory.SearchTitlesAsync(venue, "juker");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task A_musica_que_o_bar_nao_toca_continua_existindo_e_nao_pode_ser_pedida(bool externalSongsOfAnyGenre)
    {
        // Dado o código de cada música, que é o mesmo nos dois bares
        await using var factory = new JukerApiFactory(db);
        var (rock, samba) = await OpenBarsAsync(factory);
        var songs = await factory.SearchAsync(samba, "juker");
        songs.Select(song => song.Title).Should().BeEquivalentTo(Titles);
        songs.Should().OnlyContain(song => song.Playable);

        await factory.SetVenueGenresAsync(rock, Genres.Rock, externalSongsOfAnyGenre);

        // Então, no Rock, só as que têm rock podem ser pedidas, e no Samba, todas
        foreach (var song in songs)
        {
            var isRock = song.Title is "Trovoada" or "Trovoada (Karaokê)" or "Purpurina";
            (await factory.FindSongAsync(rock, song.MediaId)).Should().Be(song with { Playable = isRock });
            (await factory.FindSongAsync(samba, song.MediaId)).Should().Be(song);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task Busca_de_karaoke_no_YouTube_tambem_deixa_de_fora_a_do_catalogo_que_o_bar_nao_toca()
    {
        // Dado uma busca de karaokê que acha dois vídeos novos e três músicas do catálogo, num bar de rock que aceita o YouTube
        const string InCatalog = "Nome no YouTube";
        using var youtube = new ScriptedYouTube().Finds(
            "Boate Azul karaokê",
            new("defora00001", "Primeira de Fora"),
            new("sambakarao1", InCatalog),
            new("semgenero01", InCatalog),
            new("rockkaraok1", InCatalog),
            new("defora00002", "Última de Fora"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var (rock, samba) = await OpenBarsAsync(factory);
        await factory.SetVenueGenresAsync(rock, Genres.Rock, externalSongsOfAnyGenre: true);

        // Então ele vê os novos e o rock, e o outro bar, que toca de tudo, vê os cinco da mesma busca guardada
        (await FindAsync(rock)).Should().Equal("Primeira de Fora", "Trovoada (Karaokê)", "Última de Fora");
        (await FindAsync(samba)).Should().Equal("Primeira de Fora", "Batucada (Karaokê)", "Mormaço", "Trovoada (Karaokê)", "Última de Fora");
        youtube.Searches.Should().ContainSingle();

        async Task<IEnumerable<string>> FindAsync(VenueInfo venue) =>
            (await factory.FindOutsideAsync(venue, comanda: 12, "Boate Azul", karaoke: true)).Items.Select(song => song.Title);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task Link_de_musica_do_catalogo_segue_o_genero_dela_mesmo_no_bar_que_aceita_o_YouTube()
    {
        // Dado um bar de rock que aceita músicas do YouTube de qualquer gênero
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var (rock, samba) = await OpenBarsAsync(factory);
        await factory.SetVenueGenresAsync(rock, Genres.Rock, externalSongsOfAnyGenre: true);

        // Então o link de um samba do catálogo, ou de uma música sem gênero, não vale nele e vale no bar que toca de tudo
        foreach (var code in new[] { "sambaclipe1", "semgenero01" })
        {
            (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(code))).Error.Should().Be(QueueErrors.MediaUnavailable);
            (await factory.PasteAsync(samba, 12, LinkShortcuts.LinkTo(code))).ExternalId.Should().Be(code);
        }

        // E o de um rock do catálogo vale, tudo sem consulta ao YouTube
        (await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo("rockclipe01"))).Title.Should().Be("Trovoada");
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-03")]
    public async Task Sugestao_so_traz_os_generos_do_bar_e_a_playlist_da_casa_continua_inteira()
    {
        // Dado a mesma playlist da casa nos dois bares
        await using var factory = new JukerApiFactory(db);
        var (rock, samba) = await OpenBarsAsync(factory);
        (await factory.SuggestTitlesAsync(rock)).Should().Equal(Titles);

        // Quando o Rock passa a tocar só rock, então o celular de lá só vê o que tem rock, na ordem do bar
        await factory.SetVenueGenresAsync(rock, Genres.Rock);
        (await factory.SuggestTitlesAsync(rock)).Should().Equal("Trovoada (Karaokê)", "Purpurina", "Trovoada");
        (await factory.SuggestTitlesAsync(rock, karaokeOnly: true)).Should().Equal("Trovoada (Karaokê)");

        // E a playlist que a TV usa é a mesma, como no outro bar
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal(Titles);
        (await factory.SuggestTitlesAsync(samba)).Should().Equal(Titles);

        // E, com tudo desmarcado, todas voltam
        await factory.SetVenueGenresAsync(rock, Genres.None);
        (await factory.SuggestTitlesAsync(rock)).Should().Equal(Titles);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-03")]
    public async Task As_20_sugestoes_sao_do_bar_mesmo_com_mais_de_20_de_outro_genero_antes()
    {
        // Dado uma playlist da casa com 21 sambas e, depois deles, 21 rocks
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(
            GenreShortcuts.Sheet(
            [
                .. Enumerable.Range(1, 21).Select(number => $"Samba {number:D2};Roda Juker;clipe;dosambas{number:D3};3:00;sim;samba"),
                .. Enumerable.Range(1, 21).Select(number => $"Rock {number:D2};Banda Juker;clipe;dosrocks{number:D3};3:00;sim;rock"),
            ]),
            rock.Slug);

        await factory.SetVenueGenresAsync(rock, Genres.Rock);

        (await factory.SuggestTitlesAsync(rock)).Should().Equal(Enumerable.Range(1, 20).Select(number => $"Rock {number:D2}"));
        (await factory.PlaylistTitlesAsync(rock)).Should().HaveCount(42);
    }

    /// <summary>O Rock e o Samba, com o mesmo catálogo e a mesma playlist da casa.</summary>
    private static async Task<(VenueInfo Rock, VenueInfo Samba)> OpenBarsAsync(JukerApiFactory factory)
    {
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        await factory.ImportAsync(Sheet, rock.Slug);
        await factory.ImportAsync(Sheet, samba.Slug);
        return (rock, samba);
    }

    /// <summary>
    /// Neste bar, o título de cada uma destas músicas acha todas as versões dela, na busca comum, e a karaokê, na de karaokê. O
    /// título das outras não acha nada.
    /// </summary>
    private static async Task ShouldFindOnlyAsync(JukerApiFactory factory, VenueInfo venue, params Song[] expected)
    {
        foreach (var song in Everything)
        {
            var (versions, karaoke) = expected.Contains(song) ? (song.Versions, song.Karaoke) : ([], []);
            (await factory.SearchTitlesAsync(venue, song.Title)).Should().Equal(versions, "\"{0}\" no {1}", song.Title, venue.Name);
            (await factory.SearchTitlesAsync(venue, song.Title, karaokeOnly: true))
                .Should().Equal(karaoke, "karaokê de \"{0}\" no {1}", song.Title, venue.Name);
        }
    }

    /// <param name="Versions">Os títulos que a busca comum acha por ele, na ordem dela.</param>
    /// <param name="Karaoke">Os que a busca de karaokê acha.</param>
    private sealed record Song(string Title, string[] Versions, string[] Karaoke);
}
