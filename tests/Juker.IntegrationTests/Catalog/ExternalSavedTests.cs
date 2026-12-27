using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O resultado guardado: o que o usa, o que o renova e quem busca ao mesmo tempo (SPEC-0014, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalSavedTests(PostgresFixture db)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-02")]
    public async Task Texto_igual_vale_7_dias_para_qualquer_comanda_sem_chamada_nem_gasto()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        var start = factory.Time.GetUtcNow();

        // Dado a comanda 12, que buscou e repetiu na mesma noite: a busca é a mesma
        var first = await factory.FindOutsideAsync(rock, 12, "Boate Azul");
        first.Items.Should().ContainSingle();
        var repeated = await factory.FindOutsideAsync(rock, 12, "boate azul!");
        repeated.SearchId.Should().Be(first.SearchId);
        repeated.SearchesLeft.Should().Be(4);

        // Quando a comanda 7 e uma de outro bar buscam o mesmo, com outra caixa, acento e espaços, 6 dias depois
        factory.Time.SetUtcNow(start.AddDays(6));
        foreach (var venue in new[] { rock, samba })
        {
            var saved = await factory.FindOutsideAsync(venue, 7, " BOATE AZÚL ");

            // Então cada uma recebe as mesmas músicas, numa busca só dela, e continua com 5
            saved.Items.Should().Equal(first.Items);
            saved.SearchId.Should().NotBeEmpty().And.NotBe(first.SearchId);
            saved.SearchesLeft.Should().Be(5);
        }

        youtube.Searches.Should().ContainSingle();

        // E, 7 dias e 1 minuto depois da primeira, sai uma chamada nova, que gasta
        factory.Time.SetUtcNow(start.AddDays(7).AddMinutes(1));
        (await factory.FindOutsideAsync(rock, 7, "Boate Azul")).SearchesLeft.Should().Be(4);
        youtube.Searches.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-02")]
    public async Task Busca_so_e_achada_pela_comanda_que_a_fez_neste_bar_e_nesta_noite()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        var made = await factory.FindOutsideAsync(rock, 12, "Boate Azul");

        // Dado que outro aparelho da mesma comanda a abre, sem gastar
        var found = await factory.FindSearchAsync(await factory.GuestAsync(rock, 12), made.SearchId);
        found.Should().NotBeNull();
        found.Text.Should().Be("Boate Azul");
        found.Items.Should().Equal(made.Items);
        found.SearchesLeft.Should().Be(4);

        // Então nem outra comanda, nem a 12 de outro bar, nem um código qualquer a acham
        (await factory.FindSearchAsync(await factory.GuestAsync(rock, 7), made.SearchId)).Should().BeNull();
        (await factory.FindSearchAsync(await factory.GuestAsync(samba, 12), made.SearchId)).Should().BeNull();
        (await factory.FindSearchAsync(await factory.GuestAsync(rock, 12), Guid.NewGuid())).Should().BeNull();

        // Nem a 12 da noite seguinte
        factory.Time.Advance(TimeSpan.FromDays(1));
        (await factory.FindSearchAsync(await factory.GuestAsync(rock, 12), made.SearchId)).Should().BeNull();
        youtube.Searches.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-02")]
    public async Task Quem_ainda_tem_a_identidade_da_noite_que_acabou_nao_acha_a_busca_dela()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var guest = await factory.GuestAsync(rock, 12);
        var made = (await factory.SearchOutsideAsync(guest, "Boate Azul")).Value;

        // Dado que, um instante antes da virada das 06:00, a busca ainda abre
        var nightEnd = (await factory.GetRulesAsync(rock.Id)).NightEndsAt(factory.Time.GetUtcNow()).ToUniversalTime();
        factory.Time.SetUtcNow(nightEnd.AddSeconds(-1));
        (await factory.FindSearchAsync(guest, made.SearchId)).Should().NotBeNull();

        // Quando a noite vira, então a mesma identidade não a acha, mesmo antes da limpeza
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        (await factory.FindSearchAsync(guest, made.SearchId)).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-02")]
    public async Task Fechar_a_pagina_nao_cancela_a_chamada_e_o_resultado_fica_guardado()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        using var page = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        youtube.Hold();

        // Quando a comanda 12 fecha a página com a chamada no ar, e só depois a resposta sai
        var left = factory.SearchOutsideAsync(await factory.GuestAsync(rock, 12), "Fio de Cabelo", page.Token);
        await youtube.ArriveAsync(1, left);
        await page.CancelAsync();
        youtube.Release();
        await Task.WhenAny(left);

        // Então a comanda 7 recebe os itens sem chamada nova
        var saved = await factory.FindOutsideAsync(rock, 7, "Fio de Cabelo");
        saved.Items.Should().ContainSingle();
        saved.SearchesLeft.Should().Be(5);
        youtube.Operations.Should().Equal("search", "videos");

        // E a da 12 foi respondida: gastou dela
        (await factory.CountSearchesLeftAsync(rock, 12)).Should().Be(4);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-02")]
    public async Task Duas_comandas_ao_mesmo_tempo_fazem_duas_chamadas_e_recebem_as_mesmas_musicas()
    {
        using var youtube = new ScriptedYouTube().Finds(
            "Chitãozinho", new FakeVideo("chitao00001", "Evidências"), new FakeVideo("chitao00002", "Fio de Cabelo"));
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        youtube.Hold();

        // Quando as duas chamadas já chegaram e só então as respostas saem
        var seven = factory.FindOutsideAsync(rock, 7, "Chitãozinho");
        var twenty = factory.FindOutsideAsync(rock, 20, "Chitãozinho");
        await youtube.ArriveAsync(2, seven, twenty);
        youtube.Release();
        var found = await Task.WhenAll(seven, twenty);

        // Então cada uma gasta a sua, e as músicas são as mesmas, com o mesmo código
        youtube.Searches.Should().HaveCount(2);
        found.Should().OnlyContain(results => results.SearchesLeft == 4);
        found[0].Items.Should().HaveCount(2);
        found[1].Items.Should().Equal(found[0].Items);
        found[1].SearchId.Should().NotBe(found[0].SearchId);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-02")]
    public async Task Texto_comprido_e_cortado_em_80_e_o_curto_nao_sai_do_servidor()
    {
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var ninety = string.Concat(Enumerable.Repeat("dez letra.", 9));

        // Quando o texto tem 90 caracteres, então o YouTube recebe os 80 primeiros, sem os espaços das pontas
        await factory.FindOutsideAsync(rock, 12, $"  {ninety}  ");
        youtube.Searches.Single()["q"].Should().Be(ninety[..80]);

        // E menos de 2 caracteres que contam não gasta nem grava nada
        foreach (var text in new[] { "", "   ", "a", " é ", "a!", "?!..." })
        {
            var nothing = await factory.FindOutsideAsync(rock, 12, text);

            nothing.SearchId.Should().BeEmpty();
            nothing.Items.Should().BeEmpty();
            nothing.SearchesLeft.Should().Be(4);
        }

        youtube.Searches.Should().ContainSingle();
    }
}
