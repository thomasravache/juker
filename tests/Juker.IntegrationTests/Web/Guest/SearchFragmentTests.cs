using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>O pedaço de Buscar que o celular pede enquanto a pessoa digita (SPEC-0054, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class SearchFragmentTests(PostgresFixture db)
{
    private const string Page = "/b/rock/buscar";
    private const string Fragment = "/b/rock/buscar/trecho";
    private const string LinkLabel = "Colar link do YouTube";
    private const int Searches = 5;

    private static readonly DateOnly Night = new(2030, 1, 1);

    /// <summary>"Evidências" nas duas versões e uma playlist da casa com 2 clipes e 1 karaokê.</summary>
    private static readonly SheetSong[] Songs =
    [
        new("Tempo Perdido", House: true),
        new("Boate Azul", House: true),
        new("Fio de Cabelo", House: true, Kind: "karaoke"),
        new("Evidências", "4:38"),
        new("Evidências", "4:41", Kind: "karaoke"),
    ];

    [Theory]
    [InlineData(false, 2, 3)]
    [InlineData(true, 1, 1)]
    [Trait("Spec", "SPEC-0054:IT-01")]
    public async Task O_trecho_traz_as_mesmas_musicas_da_pagina_e_so_elas(bool karaoke, int found, int suggested)
    {
        // Dado a comanda 12, com "Boate Azul" já na fila de outra comanda e o Modo karaokê neste estado
        using var youtube = new ScriptedYouTube();
        await using var site = await OpenAsync(youtube);
        await site.RequestAsync(7, "Boate Azul");
        using var phone = await site.EnterAsync(12);
        await phone.SetKaraokeAsync(karaoke);

        foreach (var (query, count) in new[] { ("?q=evidencias", found), ("?q=e", suggested), ("", suggested), ("?q=", suggested) })
        {
            // Quando ela pede a página e o trecho com o mesmo texto
            var page = (await phone.GetAsync($"{Page}{query}")).ShouldBeOk();
            var fragment = (await phone.GetAsync($"{Fragment}{query}")).ShouldBeOk();

            // Então as músicas, e o que dá para fazer com cada uma, são as mesmas
            fragment.Songs.Should().HaveCount(count).And.Equal(page.Songs);
            fragment.Rows(GuestTexts.Suggestions).Should().Equal(page.Rows(GuestTexts.Suggestions));

            // E o resto da página fica fora, e o navegador não guarda a resposta
            fragment.CacheControl.Should().Be("no-store");
            fragment.Html.Should().NotContainAny("<html", "<header", "<nav", "name=\"link\"");
            fragment.Text.Should().NotContainAny(LinkLabel, KaraokePhone.Mode, "Bar do Rock", "Comanda 12");
            page.Text.Should().ContainAll(LinkLabel, KaraokePhone.Mode, "Bar do Rock", "Comanda 12");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:IT-01")]
    public async Task Nada_achado_traz_o_texto_da_pagina_e_a_comanda_bloqueada_nao_pede_nem_procura_fora()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await OpenAsync(youtube);
        using var phone = await site.EnterAsync(12);

        // Quando nada é achado, então vêm o texto de hoje, o botão e a conta das buscas
        var nothing = (await phone.GetAsync($"{Fragment}?q=wando")).ShouldBeOk();
        nothing.Songs.Should().BeEmpty();
        nothing.Text.Should().Contain("Não achamos “wando” no catálogo do bar. Tente só o nome da música ou do artista.")
            .And.Contain("Restam 5 de 5 buscas nesta noite.");
        nothing.Buttons.Should().Equal(KaraokePhone.SearchOutside);

        // E o que a pessoa digitou aparece como texto
        const string Script = "<script>alert(1)</script>";
        var hostile = (await phone.GetAsync($"{Fragment}?q={Uri.EscapeDataString(Script)}")).ShouldBeOk();
        hostile.Text.Should().Contain($"Não achamos “{Script}”");
        hostile.Html.Should().NotContain("<script");

        // E, com o bar sem aceitar músicas de fora, o botão some
        await site.Factory.SetExternalEnabledAsync(site.Rock, enabled: false);
        (await phone.GetAsync($"{Fragment}?q=wando")).ShouldBeOk().Buttons.Should().BeEmpty();
        await site.Factory.SetExternalEnabledAsync(site.Rock, enabled: true);

        // Quando a comanda é bloqueada, então ela vê as músicas, sem pedir nem procurar fora
        await site.BlockAsync(12);
        var blocked = (await phone.GetAsync($"{Fragment}?q=evidencias")).ShouldBeOk();
        blocked.Songs.Should().HaveCount(2).And.Equal((await phone.GetAsync($"{Page}?q=evidencias")).ShouldBeOk().Songs);
        blocked.Buttons.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:IT-01")]
    public async Task Trinta_textos_digitados_nao_chamam_o_YouTube_nem_gastam_as_buscas_da_comanda()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await OpenAsync(youtube);
        using var phone = await site.EnterAsync(12);

        // Quando o trecho é pedido com 30 textos diferentes, também com o texto parado
        for (var number = 1; number <= 30; number++)
        {
            var stopped = number % 2 == 0 ? "&parou=1" : "";
            var address = string.Create(CultureInfo.InvariantCulture, $"{Fragment}?q=inventada{number:D2}{stopped}");
            (await phone.GetAsync(address)).ShouldBeOk().Buttons.Should().Contain(KaraokePhone.SearchOutside);
        }

        // Então nada saiu para o YouTube, e a comanda continua com as 5 buscas
        youtube.Operations.Should().BeEmpty();
        (await site.Factory.CountSearchesLeftAsync(site.Rock, 12)).Should().Be(Searches);

        // E o botão do trecho ainda busca
        var (action, fields) = (await phone.GetAsync($"{Fragment}?q=wando")).ShouldBeOk().SendingOf(KaraokePhone.SearchOutside);
        (await phone.SendAsync(action, fields)).Location.Should().StartWith("/b/rock/youtube/");
        youtube.Searches.Should().ContainSingle().Which["q"].Should().Be("wando");
        (await site.Factory.CountSearchesLeftAsync(site.Rock, 12)).Should().Be(Searches - 1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:IT-02")]
    public async Task So_o_texto_parado_ou_enviado_conta_como_busca_sem_resultado()
    {
        // Dado o catálogo sem "wando", e o log do host guardado com os níveis de sempre
        using var logs = new RecordingLoggerProvider();
        using var misses = new SearchLog();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.ConfigureServices(
            services => services.AddSingleton<ILoggerProvider>(logs).AddSingleton<ILoggerProvider>(misses)));
        await site.ImportAsync(Songs);
        using var phone = await site.EnterAsync(12);

        // Quando o texto chega pela metade, ou com outro valor em "parou"
        foreach (var query in new[] { "q=wan", "q=wand", "q=wando", "q=wando&parou=x", "q=wando&parou=0", "q=wando&parou=" })
        {
            (await phone.GetAsync($"{Fragment}?{query}")).ShouldBeOk().Songs.Should().BeEmpty();
        }

        // Então ele não está na lista do painel nem no log
        (await site.Factory.ListSearchMissesAsync(site.Rock, Night)).Should().BeEmpty();
        misses.Lines.Should().BeEmpty();
        logs.Records.Where(record => record.FullText.Contains("wan", StringComparison.OrdinalIgnoreCase)).Should().BeEmpty();

        // Quando fica parado, então conta uma vez
        (await phone.GetAsync($"{Fragment}?q=wando&parou=1")).ShouldBeOk();
        (await site.Factory.ListSearchMissesAsync(site.Rock, Night)).Should().Equal(new SearchMiss("wando", 1));
        misses.Lines.Should().ContainSingle().Which.Text.Should().EndWith("wando");

        // E, enviado pelo botão, mais uma
        (await phone.GetAsync($"{Page}?q=wando")).ShouldBeOk();
        (await site.Factory.ListSearchMissesAsync(site.Rock, Night)).Should().Equal(new SearchMiss("wando", 2));
        misses.Lines.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:IT-03")]
    public async Task Sem_a_sessao_deste_bar_o_trecho_leva_a_entrada_sem_nenhuma_musica()
    {
        // Dado o rock com "Evidências", alguém que nunca entrou e alguém dentro do samba
        await using var site = await GuestSite.OpenAsync(db);
        await site.ImportAsync(Songs);
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        using var stranger = site.Phone();
        using var neighbor = await site.EnterAsync(12, samba);
        using var guest = await site.EnterAsync(12);

        // Quando pedem o trecho do rock, então vão para a entrada dele, e a resposta não tem corpo
        foreach (var query in new[] { "", "?q=evidencias", "?q=evidencias&parou=1" })
        {
            (await stranger.GetAsync($"{Fragment}{query}")).ShouldGoTo("/b/rock");
            (await neighbor.GetAsync($"{Fragment}{query}")).ShouldGoTo("/b/rock");
        }

        // E quem entrou no rock vê as músicas
        (await guest.GetAsync($"{Fragment}?q=evidencias")).ShouldBeOk().Songs.Should().HaveCount(2);
    }

    private async Task<GuestSite> OpenAsync(ScriptedYouTube youtube)
    {
        var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        await site.ImportAsync(Songs);
        return site;
    }
}
