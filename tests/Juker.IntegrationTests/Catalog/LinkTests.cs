using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O que um link colado dá, o que ele pede ao YouTube e quando é recusado (SPEC-0046, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class LinkTests(PostgresFixture db)
{
    private const string Code = "abcDEF123_-";

    private static readonly FakeVideo Studio =
        new(Code, "Boate Azul (Ao Vivo) &amp; \"Amigos\" 🎵") { Channel = "Bruno & Marrone Oficial", Duration = "PT3M25S" };

    // Um de cada formato aceito.
    private static readonly string[] Accepted =
    [
        $"https://www.youtube.com/watch?v={Code}",
        $"http://youtube.com/watch?v={Code}",
        $"youtube.com/watch?list=PL1&v={Code}&t=42s",
        $"https://m.youtube.com/watch?v={Code}",
        $"https://music.youtube.com/watch?v={Code}&si=x",
        $"https://youtu.be/{Code}?si=x",
        $"https://www.youtube.com/shorts/{Code}/",
        $"  HTTPS://WWW.YOUTUBE.COM/watch?v={Code}  ",
    ];

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Musica_importada_volta_sem_consulta_com_o_titulo_e_o_tipo_dela()
    {
        // Dado "Evidências" importada, que no YouTube tem outro título
        using var youtube = new ScriptedYouTube().Knows(new FakeVideo(Code, "Evidências (Clipe Oficial)"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet($"Evidências;Chitãozinho & Xororó;clipe;{Code};4:38;sim"), "rock");
        var imported = await factory.SearchByTitleAsync(rock, "Evidências");

        // Quando a comanda 12 cola o link dela, em cada formato aceito, então volta a mesma música
        foreach (var link in Accepted)
        {
            (await factory.PasteAsync(rock, 12, link)).Should().Be(imported);
        }

        // E também 31 dias depois: a importada não vence
        factory.Time.Advance(TimeSpan.FromDays(31));
        (await factory.PasteAsync(rock, 12, Accepted[0])).Should().Be(imported);
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Video_novo_e_consultado_uma_vez_e_volta_com_tipo_Outro_e_o_texto_do_YouTube()
    {
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        var song = await factory.PasteAsync(rock, 12, Accepted[0]);

        // Então sai uma consulta só, com o código do vídeo e sem o endereço colado
        youtube.Operations.Should().Equal("videos");
        youtube.VideoLists.Single().Should().BeEquivalentTo(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["part"] = "snippet,contentDetails,status",
            ["id"] = Code,
            ["key"] = YouTubeShortcuts.Key,
        });

        // E a música vem com o título e o canal sem alteração, e quem vai pedir a acha
        (song.Provider, song.ExternalId, song.Title, song.Artist, song.Kind, song.Duration, song.Playable)
            .Should().Be(("youtube", Code, Studio.Title, Studio.Channel, MediaKind.Other, new TimeSpan(0, 3, 25), true));
        (await factory.FindSongAsync(rock, song.MediaId)).Should().Be(song);

        // E o vídeo passa a ser conhecido, em qualquer formato e por qualquer comanda
        foreach (var link in Accepted)
        {
            (await factory.PasteAsync(rock, 7, link)).Should().Be(song);
        }

        youtube.Operations.Should().ContainSingle();

        // E continua fora da busca comum e das sugestões
        (await factory.SearchAsync(rock, "boate azul")).Should().BeEmpty();
        (await factory.PlaylistTitlesAsync(rock)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Video_que_uma_busca_ja_trouxe_nao_e_consultado()
    {
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var found = await factory.FindOutsideAsync(rock, 7, "Boate Azul");

        (await factory.PasteAsync(rock, 12, Accepted[0])).Should().Be(found.Items.Single());

        youtube.Operations.Should().Equal("search", "videos");
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Dados_de_fora_valem_30_dias_e_depois_sao_consultados_de_novo()
    {
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var start = factory.Time.GetUtcNow();
        var song = await factory.PasteAsync(rock, 12, Accepted[0]);
        youtube.Knows(Studio with { Title = "Boate Azul (Remasterizada)", Duration = "PT3M30S" });

        // Com 30 dias, os dados ainda servem
        factory.Time.SetUtcNow(start.AddDays(30));
        (await factory.PasteAsync(rock, 12, Accepted[0])).Should().Be(song);
        youtube.Operations.Should().ContainSingle();

        // Com 31, antes de qualquer limpeza, sai outra consulta, e a música é a mesma com os dados novos
        factory.Time.SetUtcNow(start.AddDays(31));
        var renewed = await factory.PasteAsync(rock, 12, Accepted[0]);
        renewed.Should().Be(song with { Title = "Boate Azul (Remasterizada)", Duration = new TimeSpan(0, 3, 30) });
        youtube.Operations.Should().HaveCount(2);

        // E os 30 dias recomeçam
        factory.Time.SetUtcNow(start.AddDays(61));
        (await factory.PasteAsync(rock, 12, Accepted[0])).Should().Be(renewed);
        youtube.Operations.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Video_vencido_que_virou_privado_nao_volta_com_os_dados_velhos()
    {
        // Dado um vídeo de fora que ainda está no banco, com dados de 31 dias, e que o dono tornou privado
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var song = await factory.PasteAsync(rock, 12, Accepted[0]);
        factory.Time.Advance(TimeSpan.FromDays(31));
        (await factory.FindSongAsync(rock, song.MediaId)).Should().Be(song);
        youtube.Knows(Studio with { IsPrivate = true });

        // Quando colam o link dele, então ele é consultado e recusado, também na segunda vez
        (await factory.AddByLinkAsync(rock, 12, Accepted[0])).Error.Should().Be(QueueErrors.MediaUnavailable);
        (await factory.AddByLinkAsync(rock, 7, Accepted[0])).Error.Should().Be(QueueErrors.MediaUnavailable);
        youtube.Operations.Should().HaveCount(3);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Video_privado_inexistente_ou_reprovado_no_filtro_nao_esta_disponivel()
    {
        using var youtube = new ScriptedYouTube().Knows(
            new FakeVideo("privado0001", "Privado") { IsPrivate = true },
            new FakeVideo("semembed002", "Sem player") { IsEmbeddable = false },
            new FakeVideo("aovivo00003", "Sem duração") { Duration = null });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        foreach (var code in new[] { "privado0001", "semembed002", "aovivo00003", "naoexiste04" })
        {
            (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(code))).Error.Should().Be(QueueErrors.MediaUnavailable, "é o vídeo {0}", code);
        }

        youtube.Operations.Should().HaveCount(4);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Vetada_so_nao_vale_no_bar_e_a_que_falhou_na_TV_nao_vale_em_nenhum()
    {
        // Dado duas músicas importadas e duas de fora, nos dois bares
        FakeVideo[] outside = [new("vetado00001", "Forró Vetado"), new("quebrado002", "Forró Quebrado")];
        using var youtube = new ScriptedYouTube().Knows(outside);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;catalogo001;4:38;", "Fio de Cabelo;Banda;clipe;catalogo002;4:00;"));
        (string Banned, string Broken)[] pairs = [("catalogo001", "catalogo002"), (outside[0].Id, outside[1].Id)];
        foreach (var (banned, broken) in pairs)
        {
            await factory.SetBannedAsync(rock, (await factory.PasteAsync(rock, 7, LinkShortcuts.LinkTo(banned))).MediaId, banned: true);
            await factory.MarkUnplayableAsync((await factory.PasteAsync(rock, 7, LinkShortcuts.LinkTo(broken))).MediaId);
        }

        // Quando a comanda 12 cola os links, então nenhum vale no rock, e só a vetada vale no samba
        foreach (var (banned, broken) in pairs)
        {
            (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(banned))).Error.Should().Be(QueueErrors.MediaUnavailable);
            (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(broken))).Error.Should().Be(QueueErrors.MediaUnavailable);
            (await factory.PasteAsync(samba, 12, LinkShortcuts.LinkTo(banned))).ExternalId.Should().Be(banned);
            (await factory.AddByLinkAsync(samba, 12, LinkShortcuts.LinkTo(broken))).Error.Should().Be(QueueErrors.MediaUnavailable);
        }

        // E só as duas de fora foram consultadas, uma vez cada
        youtube.Operations.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Acima_da_duracao_maxima_do_bar_a_musica_e_comprida_demais()
    {
        // Dado o Bar do Rock, de vídeos até 10 minutos, e o Bar do Samba, até 12
        using var youtube = new ScriptedYouTube().Knows(
            new FakeVideo("dozeminuto1", "Doze de fora") { Duration = "PT12M" },
            new FakeVideo("dezminutos2", "Dez de fora") { Duration = "PT10M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await factory.ImportAsync(CatalogShortcuts.Sheet("Maratona;Banda;clipe;catalogo001;12:00;"));

        // Então a de 12 não vale no rock, de fora ou importada, nem na segunda vez, e vale no samba
        foreach (var code in new[] { "dozeminuto1", "dozeminuto1", "catalogo001" })
        {
            (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(code))).Error.Should().Be(QueueErrors.MediaTooLong);
            (await factory.PasteAsync(samba, 12, LinkShortcuts.LinkTo(code))).Duration.Should().Be(TimeSpan.FromMinutes(12));
        }

        youtube.Operations.Should().ContainSingle();

        // E a de 10 exatos vale no rock
        (await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo("dezminutos2"))).Duration.Should().Be(TimeSpan.FromMinutes(10));
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Link_que_nao_e_de_video_do_YouTube_e_recusado_sem_nenhuma_chamada()
    {
        // Dado um vídeo que existe, para o link verdadeiro dar certo no fim
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        string[] links =
        [
            $"https://www.youtube.com@evil.com/watch?v={Code}",
            "http://169.254.169.254/",
            $"https://youtube.com.evil.com/watch?v={Code}",
            $"https://evil.com/youtu.be/{Code}",
            $"{youtube.BaseUrl}videos?v={Code}",
            $"https://www.youtube.com:8080/watch?v={Code}",
            "https://www.youtube.com/playlist?list=PL1",
            Code,
            $"olha essa https://youtu.be/{Code}",
            "https://youtu.be/abcDEF\0123_-",
            "\0",
            $"https://www.youtube.com/watch?v={Code}&x=".PadRight(501, 'a'),
            "",
        ];

        foreach (var link in links)
        {
            (await factory.AddByLinkAsync(rock, 12, link)).Error.Should().Be(LinkShortcuts.Invalid, "o link é {0}", link);
        }

        youtube.Operations.Should().BeEmpty();
        (await factory.PasteAsync(rock, 12, Accepted[0])).Title.Should().Be(Studio.Title);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Com_mais_de_um_motivo_vale_o_primeiro_da_lista()
    {
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;catalogo001;4:38;"));
        string[] links = ["https://vimeo.com/1", LinkShortcuts.LinkTo("catalogo001"), Accepted[0]];
        await factory.BlockComandaAsync(rock, 12);

        // Bloqueada: antes de olhar o link, e mesmo que a música já seja conhecida
        foreach (var link in links)
        {
            (await factory.AddByLinkAsync(rock, 12, link)).Error.Should().Be(QueueErrors.ComandaBlocked);
        }

        // Desligado: antes do bloqueio
        await factory.SetExternalEnabledAsync(rock, enabled: false);
        foreach (var link in links)
        {
            (await factory.AddByLinkAsync(rock, 12, link)).Error.Should().Be(ExternalShortcuts.Off);
            (await factory.AddByLinkAsync(rock, 7, link)).Error.Should().Be(ExternalShortcuts.Off);
        }

        // Ligado de novo e sem buscas por comanda, dá no mesmo
        await factory.SetExternalEnabledAsync(rock, enabled: true);
        await factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", "0");
        (await factory.AddByLinkAsync(rock, 7, Accepted[0])).Error.Should().Be(ExternalShortcuts.Off);
        youtube.Operations.Should().BeEmpty();

        // E, com o bar aceitando, a 7 cola normalmente
        await factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", "1");
        await factory.PasteAsync(rock, 7, Accepted[0]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Cota_da_busca_no_fim_nao_para_os_links_nem_o_contrario()
    {
        using var youtube = new ScriptedYouTube()
            .Knows(Studio)
            .FailsSearch(HttpStatusCode.Forbidden, ScriptedYouTube.ErrorBody("quotaExceeded"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        (await factory.SearchOutsideAsync(rock, 12, "Boate Azul")).Error.Should().Be(ExternalShortcuts.Unavailable);
        (await factory.SearchOutsideAsync(rock, 12, "Boate Azul")).Error.Should().Be(ExternalShortcuts.Unavailable);
        youtube.Searches.Should().ContainSingle("a busca está fechada até a cota virar");

        // Então o link novo ainda é consultado, nos dois bares
        (await factory.PasteAsync(rock, 12, Accepted[0])).Title.Should().Be(Studio.Title);
        youtube.Knows(new FakeVideo("nosamba0001", "No samba"));
        await factory.PasteAsync(samba, 12, LinkShortcuts.LinkTo("nosamba0001"));
        youtube.VideoLists.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task Cota_dos_videos_no_fim_nao_fecha_a_busca()
    {
        using var youtube = new ScriptedYouTube().FailsVideos(HttpStatusCode.Forbidden, ScriptedYouTube.ErrorBody("quotaExceeded"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        (await factory.AddByLinkAsync(rock, 12, Accepted[0])).Error.Should().Be(LinkShortcuts.Unavailable);

        (await factory.FindOutsideAsync(rock, 12, "Boate Azul")).Items.Should().ContainSingle();
    }
}
