using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Os 10 links de cada comanda por noite: o que gasta, o que não gasta e o que devolve (SPEC-0046, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class LinkLimitTests(PostgresFixture db)
{
    private const HttpStatusCode Down = HttpStatusCode.ServiceUnavailable;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Trinta_links_novos_ao_mesmo_tempo_dao_10_consultas_e_20_recusas()
    {
        const int Attempts = 30;
        var videos = LinkShortcuts.Videos("juntos0", Attempts);
        var others = LinkShortcuts.Videos("outros0", 3);
        using var youtube = new ScriptedYouTube().Knows([.. videos, .. others]);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;catalogo001;4:38;"));
        var evidencias = await factory.SearchByTitleAsync(rock, "Evidências");

        // Dado a comanda 12, que colou 2 links inválidos, um conhecido e um que falhou: nada disso gasta
        (await factory.AddByLinkAsync(rock, 12, "https://vimeo.com/1")).Error.Should().Be(LinkShortcuts.Invalid);
        (await factory.AddByLinkAsync(rock, 12, "https://www.youtube.com/playlist?list=PL1")).Error.Should().Be(LinkShortcuts.Invalid);
        await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo("catalogo001"));
        youtube.FailsVideos(Down).FailsVideos(Down);
        (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(videos[0].Id))).Error.Should().Be(LinkShortcuts.Unavailable);
        youtube.VideoLists.Should().HaveCount(2);

        // Quando 30 aparelhos dela colam vídeos novos no mesmo instante
        var together = new Rendezvous(Attempts);
        var results = await Task.WhenAll(videos.Select(video => Task.Run(
            async () =>
            {
                var guest = await factory.GuestAsync(rock, 12);
                await together.ArriveAsync(Ct);
                return await factory.AddByLinkAsync(guest, LinkShortcuts.LinkTo(video.Id));
            },
            Ct)));

        // Então 10 são consultados e 20 recusados
        var added = results.Where(result => result.IsSuccess).Select(result => result.Value).ToList();
        added.Should().HaveCount(LinkShortcuts.Limit);
        results.Where(result => result.IsFailure).Select(result => result.Error)
            .Should().HaveCount(20).And.OnlyContain(error => error == LinkShortcuts.LimitReached);
        youtube.VideoLists.Should().HaveCount(2 + LinkShortcuts.Limit);

        // E, sem nenhum link, a 12 ainda pede o que o Juker conhece, importado ou de fora
        (await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo("catalogo001"))).Should().Be(evidencias);
        (await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo(added[0].ExternalId))).Should().Be(added[0]);

        // E link inválido continua inválido, e a música vetada, indisponível: o limite vem depois
        (await factory.AddByLinkAsync(rock, 12, "https://vimeo.com/1")).Error.Should().Be(LinkShortcuts.Invalid);
        await factory.SetBannedAsync(rock, added[1].MediaId, banned: true);
        (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(added[1].ExternalId))).Error.Should().Be(QueueErrors.MediaUnavailable);

        // E a comanda 7 cola um novo normalmente
        await factory.PasteAsync(rock, 7, LinkShortcuts.LinkTo(others[0].Id));

        // E, num segundo host sobre o mesmo banco, a 12 continua sem links, e a 7 cola
        await using var second = factory.OpenOther(db, youtube);
        await second.ShouldHaveNoLinksAsync(youtube, rock, 12);
        await second.PasteAsync(rock, 7, LinkShortcuts.LinkTo(others[1].Id));

        // E, na noite seguinte, a 12 cola de novo
        second.Time.Advance(TimeSpan.FromDays(1));
        await second.PasteAsync(rock, 12, LinkShortcuts.LinkTo(others[2].Id));
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task A_conta_e_da_comanda_no_bar_e_na_noite()
    {
        var videos = LinkShortcuts.Videos("contas0", 32);
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();

        // Dado a comanda 12 sem links no rock, cada um colado num aparelho
        await factory.PasteAllAsync(rock, 12, videos[..10]);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);

        // Então a 12 do samba tem os 10 dela
        await factory.PasteAllAsync(samba, 12, videos[10..20]);
        await factory.ShouldHaveNoLinksAsync(youtube, samba, 12);

        // E, na noite seguinte, a do rock tem 10 de novo, e não mais que isso
        factory.Time.Advance(TimeSpan.FromDays(1));
        await factory.PasteAllAsync(rock, 12, videos[20..30]);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Links_e_buscas_tem_contas_separadas()
    {
        var videos = LinkShortcuts.Videos("separa0", 30);
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Dado 30 links de três comandas em menos de uma hora, mais que as 25 buscas que cabem nela
        await factory.PasteAllAsync(rock, 12, videos[..10]);
        await factory.PasteAllAsync(rock, 7, videos[10..20]);
        await factory.PasteAllAsync(rock, 8, videos[20..]);

        // Então a 12, sem links, ainda tem as 5 buscas
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(5);
        for (var number = 1; number <= 5; number++)
        {
            await factory.FindOutsideAsync(rock, 12, $"música {number}");
        }

        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);

        // E a 20, sem buscas, ainda tem os 10 links
        for (var number = 6; number <= 10; number++)
        {
            await factory.FindOutsideAsync(rock, 20, $"música {number}");
        }

        (await factory.SearchOutsideAsync(rock, 20, "mais uma")).Error.Should().Be(ExternalShortcuts.LimitReached("as 5 buscas"));
        var more = LinkShortcuts.Videos("depois0", 10);
        youtube.Knows(more);
        await factory.PasteAllAsync(rock, 20, more);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 20);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Video_que_nao_serve_tambem_gasta_o_link()
    {
        // Dado um vídeo privado, um de 12 minutos e, os outros, que não existem
        using var youtube = new ScriptedYouTube().Knows(
            new FakeVideo("privado0001", "Privado") { IsPrivate = true },
            new FakeVideo("dozeminuto2", "Doze minutos") { Duration = "PT12M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo("privado0001"))).Error.Should().Be(QueueErrors.MediaUnavailable);
        (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo("dozeminuto2"))).Error.Should().Be(QueueErrors.MediaTooLong);
        foreach (var missing in LinkShortcuts.Videos("naotem0", 8))
        {
            (await factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(missing.Id))).Error.Should().Be(QueueErrors.MediaUnavailable);
        }

        youtube.VideoLists.Should().HaveCount(LinkShortcuts.Limit);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Link_no_ar_ja_conta_e_volta_se_o_YouTube_falhar()
    {
        var videos = LinkShortcuts.Videos("noar000", 11);
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.PasteAllAsync(rock, 12, videos[..9]);

        // Dado o 10º link com a resposta presa, então o 11º não sai
        youtube.FailsVideos(Down).FailsVideos(Down).Hold();
        var onAir = factory.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(videos[9].Id));
        await youtube.ArriveAsync(10, onAir);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);

        // Quando o 10º falha, então a vez volta, e uma só
        youtube.Release();
        (await onAir).Error.Should().Be(LinkShortcuts.Unavailable);
        await factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo(videos[10].Id));
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Vaga_sem_resposta_ha_mais_de_1_minuto_volta_para_a_comanda()
    {
        // Dado um processo que parou com 10 links da comanda 12 no ar, e o que entrou no lugar dele, sobre o mesmo banco
        using var silent = new ScriptedYouTube();
        await using var stuck = new JukerApiFactory(db).UseYouTube(silent);
        var rock = await stuck.CreateVenueAsync("rock", "Bar do Rock");
        var start = stuck.Time.GetUtcNow();
        silent.Hold();
        var lost = LinkShortcuts.Videos("parados", LinkShortcuts.Limit)
            .Select(video => stuck.AddByLinkAsync(rock, 12, LinkShortcuts.LinkTo(video.Id)))
            .ToArray();
        await silent.ArriveAsync(LinkShortcuts.Limit, lost);
        var videos = LinkShortcuts.Videos("depois0", LinkShortcuts.Limit);
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var current = stuck.OpenOther(db, youtube);

        // Então, antes de 1 minuto, o link novo é recusado
        current.Time.SetUtcNow(start.AddSeconds(59));
        await current.ShouldHaveNoLinksAsync(youtube, rock, 12);

        // E, depois, voltam as 10 vagas, e só elas
        current.Time.SetUtcNow(start.AddSeconds(61));
        await current.PasteAllAsync(rock, 12, videos);
        await current.ShouldHaveNoLinksAsync(youtube, rock, 12);

        // E a vaga respondida não volta com o tempo
        current.Time.SetUtcNow(start.AddMinutes(10));
        await current.ShouldHaveNoLinksAsync(youtube, rock, 12);

        silent.Release();
        await Task.WhenAll(lost);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Fechar_a_pagina_no_meio_nao_faz_a_comanda_perder_um_link_a_toa()
    {
        var videos = LinkShortcuts.Videos("fechou0", 10);
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        using var page = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        youtube.Hold();

        // Quando a página fecha com a consulta no ar
        var left = factory.AddByLinkAsync(await factory.GuestAsync(rock, 12), LinkShortcuts.LinkTo(videos[0].Id), page.Token);
        await youtube.ArriveAsync(1, left);
        await page.CancelAsync();
        youtube.Release();
        await Task.WhenAny(left);

        // Então ou o vídeo ficou conhecido, ou a vez voltou: os 10 vídeos cabem nos 10 links
        await factory.PasteAllAsync(rock, 12, videos);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 12);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(10)]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Comandas_que_colam_o_mesmo_video_novo_ao_mesmo_tempo_recebem_a_mesma_musica(int comandas)
    {
        var videos = LinkShortcuts.Videos("sobrou0", 10);
        var same = new FakeVideo("mesmovideo1", "Boate Azul");
        using var youtube = new ScriptedYouTube().Knows([same, .. videos]);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        youtube.Hold();

        // Quando todas as chamadas já chegaram e só então as respostas saem
        var pasting = Enumerable.Range(20, comandas).Select(comanda => factory.AddByLinkAsync(rock, comanda, LinkShortcuts.LinkTo(same.Id))).ToArray();
        await youtube.ArriveAsync(comandas, pasting);
        youtube.Release();
        var results = await Task.WhenAll(pasting);

        // Então cada comanda fez a sua consulta, e a música é uma só
        youtube.VideoLists.Should().HaveCount(comandas);
        results.Should().OnlyContain(result => result.Error == null);
        results.Select(result => result.Value).Distinct().Should().ContainSingle().Which.Title.Should().Be(same.Title);

        // E cada uma gastou o seu: à 21 sobram 9
        await factory.PasteAllAsync(rock, 21, videos[..9]);
        await factory.ShouldHaveNoLinksAsync(youtube, rock, 21);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task Musica_importada_com_a_consulta_no_ar_fica_com_os_dados_da_planilha()
    {
        using var youtube = new ScriptedYouTube().Knows(new FakeVideo("importada01", "Título do YouTube"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        youtube.Hold();
        var pasting = factory.PasteAsync(rock, 12, LinkShortcuts.LinkTo("importada01"));
        await youtube.ArriveAsync(1, pasting);

        // Quando a planilha traz o mesmo vídeo antes de a resposta sair
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;importada01;4:38;"));
        youtube.Release();

        // Então a comanda recebe a música da planilha
        var imported = await factory.SearchByTitleAsync(rock, "Evidências");
        (await pasting).Should().Be(imported);
        (await factory.FindSongAsync(rock, imported.MediaId)).Should().Be(imported);
    }
}
