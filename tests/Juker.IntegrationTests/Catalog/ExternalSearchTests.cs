using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O que uma busca pede ao YouTube e o que ela traz (SPEC-0014, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalSearchTests(PostgresFixture db)
{
    private static readonly FakeVideo Studio =
        new("estudio0001", "Boate Azul (Ao Vivo) &amp; \"Amigos\" 🎵") { Channel = "Bruno & Marrone Oficial", Duration = "PT3M25S" };

    private static readonly FakeVideo NotEmbeddable = new("semembed002", "Boate Azul Clipe") { IsEmbeddable = false };
    private static readonly FakeVideo Lyrics = new("comletra003", "BOATE AZUL - LETRA") { Channel = "Letras", Duration = "PT45S" };
    private static readonly FakeVideo Karaoke = new("karaoke0004", "Boate Azul Karaokê") { Channel = "Cante", Duration = "PT4M10S" };

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-01")]
    public async Task Busca_faz_as_duas_chamadas_do_contrato_e_traz_o_que_toca_na_ordem_do_YouTube()
    {
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio, NotEmbeddable, Lyrics, Karaoke);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando a comanda 12 busca
        var found = await factory.FindOutsideAsync(rock, 12, "Boate Azul");

        // Então sai uma chamada de cada, com os parâmetros do contrato e mais nada
        youtube.Operations.Should().Equal("search", "videos");
        youtube.Searches.Single().Should().BeEquivalentTo(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["part"] = "snippet",
            ["type"] = "video",
            ["videoEmbeddable"] = "true",
            ["regionCode"] = "BR",
            ["relevanceLanguage"] = "pt",
            ["maxResults"] = "20",
            ["q"] = "Boate Azul",
            ["key"] = YouTubeShortcuts.Key,
        });
        var videos = youtube.VideoLists.Single();
        videos.Keys.Should().BeEquivalentTo("part", "id", "key");
        videos["part"].Should().Be("snippet,contentDetails,status");
        videos["id"].Split(',').Should().BeEquivalentTo(Studio.Id, NotEmbeddable.Id, Lyrics.Id, Karaoke.Id);

        // E voltam os três que tocam, na ordem recebida, com o título e o canal como estão no YouTube
        found.SearchId.Should().NotBeEmpty();
        found.Text.Should().Be("Boate Azul");
        found.SearchesLeft.Should().Be(4);
        found.Items.Select(item => (item.ExternalId, item.Title, item.Artist, item.Duration)).Should().Equal(
            (Studio.Id, Studio.Title, Studio.Channel, new TimeSpan(0, 3, 25)),
            (Lyrics.Id, Lyrics.Title, Lyrics.Channel, new TimeSpan(0, 0, 45)),
            (Karaoke.Id, Karaoke.Title, Karaoke.Channel, new TimeSpan(0, 4, 10)));
        found.Items.Should().OnlyContain(item => item.Kind == MediaKind.Other && item.Playable);
        found.Items.Select(item => item.MediaId).Should().OnlyHaveUniqueItems();

        // E quem vai pedir acha cada uma
        foreach (var item in found.Items)
        {
            (await factory.FindSongAsync(rock, item.MediaId)).Should().Be(item);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-01")]
    public async Task O_que_veio_de_fora_so_entra_na_busca_comum_quando_e_importado()
    {
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio, NotEmbeddable, Lyrics, Karaoke);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;catalogo001;4:38;sim"), "rock");
        var found = await factory.FindOutsideAsync(rock, 12, "Boate Azul");

        // Dado que a busca comum e as sugestões não mostram nada disso
        (await factory.SearchAsync(rock, "boate azul")).Should().BeEmpty();
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Evidências");

        // Quando um deles é importado por planilha
        await factory.ImportAsync(CatalogShortcuts.Sheet($"Boate Azul;Bruno e Marrone;clipe;{Studio.Id};3:20;"));

        // Então só ele passa a aparecer, com os dados da planilha e o mesmo código
        var song = (await factory.SearchAsync(rock, "boate azul")).Should().ContainSingle().Subject;
        song.MediaId.Should().Be(found.Items[0].MediaId);
        (song.Title, song.Artist, song.Kind).Should().Be(("Boate Azul", "Bruno e Marrone", MediaKind.Clip));

        // E uma busca nova que o acha não troca o que a planilha disse
        youtube.Finds("Bruno e Marrone", Studio, Lyrics);
        var again = await factory.FindOutsideAsync(rock, 7, "Bruno e Marrone");
        again.Items.Select(item => (item.MediaId, item.Title, item.Kind)).Should().Equal(
            (song.MediaId, "Boate Azul", MediaKind.Clip),
            (found.Items[1].MediaId, Lyrics.Title, MediaKind.Other));
        (await factory.SearchTitlesAsync(rock, "boate azul")).Should().Equal("Boate Azul");
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-01")]
    public async Task Vetada_no_bar_com_falha_na_TV_ou_comprida_demais_sai_da_leitura()
    {
        // Dado o Bar do Rock, de vídeos até 10 minutos, e o Bar do Samba, até 12
        var eleven = new FakeVideo("onzeminut05", "Boate Azul Completa") { Duration = "PT11M" };
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio, Lyrics, Karaoke, eleven);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        var guest = await factory.GuestAsync(rock, 12);
        var found = (await factory.SearchOutsideAsync(guest, "Boate Azul")).Value;
        found.Items.Select(item => item.ExternalId).Should().Equal(Studio.Id, Lyrics.Id, Karaoke.Id);

        // Quando um é vetado no rock e outro falha na TV
        await factory.SetBannedAsync(rock, found.Items[0].MediaId, banned: true);
        await factory.MarkUnplayableAsync(found.Items[1].MediaId);

        // Então os dois saem da página já aberta, e no samba só falta o que falhou
        var reopened = await factory.FindSearchAsync(guest, found.SearchId);
        reopened.Should().NotBeNull();
        reopened.Items.Select(item => item.ExternalId).Should().Equal(Karaoke.Id);
        (await factory.FindOutsideAsync(samba, 12, "Boate Azul")).Items.Select(item => item.ExternalId)
            .Should().Equal(Studio.Id, Karaoke.Id, eleven.Id);
        youtube.Searches.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-01")]
    public async Task Caractere_nulo_no_texto_conta_como_espaco()
    {
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // O Postgres não guarda esse caractere: sem a troca, a busca acabaria em exceção
        var found = await factory.FindOutsideAsync(rock, 12, "\0Boate\0Azul");

        found.Text.Should().Be("Boate Azul");
        found.Items.Select(item => item.ExternalId).Should().Equal(Studio.Id);
        youtube.Searches.Should().ContainSingle().Which["q"].Should().Be("Boate Azul");
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-01")]
    public async Task Caractere_nulo_no_titulo_ou_no_canal_vira_espaco()
    {
        var broken = new FakeVideo("comnulo0006", "Boate\0Azul") { Channel = "Canal\0de Fora" };
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", broken, Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Um vídeo assim não pode derrubar a busca inteira
        var found = await factory.FindOutsideAsync(rock, 12, "Boate Azul");

        found.Items.Select(item => item.ExternalId).Should().Equal(broken.Id, Studio.Id);
        (found.Items[0].Title, found.Items[0].Artist).Should().Be(("Boate Azul", "Canal de Fora"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-01")]
    public async Task Item_da_busca_sem_codigo_de_video_e_ignorado_e_os_outros_valem()
    {
        // Dado um canal, um item sem código e um vazio no meio de dois vídeos
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio, Lyrics).AnswersSearch(
            $$"""
            { "items": [
              { "id": { "kind": "youtube#channel", "channelId": "UCcanaldefora" } },
              { "id": { "kind": "youtube#video", "videoId": "{{Studio.Id}}" } },
              { "id": { "kind": "youtube#video", "videoId": "" } },
              { "snippet": { "title": "Sem código" } },
              { "id": { "kind": "youtube#video", "videoId": "{{Lyrics.Id}}" } }
            ] }
            """);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        var found = await factory.FindOutsideAsync(rock, 12, "Boate Azul");

        // Então só os dois vídeos são pedidos e voltam, na ordem
        youtube.VideoLists.Should().ContainSingle().Which["id"].Split(',').Should().BeEquivalentTo(Studio.Id, Lyrics.Id);
        found.Items.Select(item => item.ExternalId).Should().Equal(Studio.Id, Lyrics.Id);
        found.SearchesLeft.Should().Be(4);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-01")]
    public async Task Busca_sem_nada_gasta_uma_e_nao_pede_os_videos()
    {
        using var youtube = new ScriptedYouTube().Finds("Nada Disso");
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        var found = await factory.FindOutsideAsync(rock, 12, "Nada Disso");

        found.Items.Should().BeEmpty();
        found.SearchId.Should().NotBeEmpty();
        found.SearchesLeft.Should().Be(4);
        youtube.Operations.Should().Equal("search");

        // E o resultado vazio também fica guardado
        (await factory.FindOutsideAsync(rock, 7, "nada disso")).SearchesLeft.Should().Be(5);
        youtube.Operations.Should().Equal("search");
    }
}
