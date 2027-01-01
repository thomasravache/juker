using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>O bar que escolheu gêneros, pelas telas do cliente e pela TV (SPEC-0057, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VenueGenreTests(PostgresFixture db)
{
    private const string Buscar = "/b/rock/buscar";
    private const string Orders = "/b/rock/pedidos";
    private const string LinkOrders = "/b/rock/link";
    private const string YouTube = "/b/rock/youtube";

    // Os códigos que as músicas da planilha ganham, na ordem dela.
    private const string RockCode = "juker000001";
    private const string SambaCode = "juker000002";
    private const string WithoutGenreCode = "juker000003";

    private static readonly SheetSong[] Songs =
    [
        new("Trovoada", House: true, Genre: "rock"),
        new("Batucada", House: true, Genre: "samba"),
        new("Mormaço"),
    ];

    private static readonly FakeVideo First = new("defora00001", "Primeira de Fora");
    private static readonly FakeVideo Last = new("defora00002", "Última de Fora");
    private static readonly FakeVideo Linked = new("sohporlink1", "Só por Link");

    /// <summary>Os caminhos por que o cliente ainda alcança um samba. Cada um devolve o envio, preparado quando o bar tocava de tudo.</summary>
    private static readonly Dictionary<string, Func<GuestSite, GuestPhone, Task<Sending>>> Paths = new(StringComparer.Ordinal)
    {
        ["pelo código"] = async (site, _) => new(Orders, ("mediaId", (await site.SongAsync("Batucada")).MediaId)),
        ["pelo código copiado de outro bar"] = async (site, _) =>
        {
            // AB-01: o Bar do Samba toca de tudo e mostra o código a quem está lá
            using var visitor = await site.EnterAsync(12, await site.Factory.CreateVenueAsync("samba", "Bar do Samba"));
            var found = (await visitor.GetAsync("/b/samba/buscar?q=batucada")).ShouldBeOk();
            return new(Orders, ("mediaId", found.ValuesOf("mediaId").Should().ContainSingle().Subject));
        },
        ["Pedir de novo"] = async (site, phone) =>
        {
            // O pedido da tela, que a pessoa tirou da fila depois
            (await phone.SendAsync(Orders, ("mediaId", (await site.SongAsync("Batucada")).MediaId))).Status.Should().Be(HttpStatusCode.SeeOther);
            await site.RemoveOwnAsync((await site.QueueAsync()).Next.Should().ContainSingle().Subject);
            var (action, fields) = (await phone.GetAsync("/b/rock/minhas")).ShouldBeOk().SendingOf("Pedir de novo");
            return new(action, fields);
        },
        ["pelo link"] = (_, _) => Task.FromResult(new Sending(LinkOrders, ("link", LinkShortcuts.LinkTo(SambaCode)))),
    };

    /// <summary>Cada caminho, e se o bar aceita músicas do YouTube de qualquer gênero, o que não muda nada para a do catálogo.</summary>
    public static TheoryData<string, bool> Refused => new()
    {
        { "pelo código", false },
        { "pelo código", true },
        { "pelo código copiado de outro bar", false },
        { "Pedir de novo", false },
        { "Pedir de novo", true },
        { "pelo link", true },
    };

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-01")]
    public async Task Buscar_diz_o_que_o_bar_toca_e_so_mostra_o_que_ele_toca()
    {
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        (await phone.GetAsync(Buscar)).ShouldBeOk().Text.Should().NotContain("Este bar toca");

        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock | Genres.BluesJazz);

        // Então a página e o trecho que muda ao digitar só têm o rock, e o resto é nada achado, com o texto de sempre
        foreach (var address in new[] { Buscar, $"{Buscar}/trecho" })
        {
            (await phone.GetAsync(address)).ShouldBeOk().Rows(GuestTexts.Suggestions).Should().ContainSingle().Which.Should().Contain("Trovoada");
            (await phone.GetAsync($"{address}?q=trovoada")).ShouldBeOk().Songs.Should().ContainSingle().Which.Should().Contain("Trovoada");
            foreach (var query in new[] { "batucada", "mormaço" })
            {
                var nothing = (await phone.GetAsync($"{address}?q={Uri.EscapeDataString(query)}")).ShouldBeOk();
                nothing.Songs.Should().BeEmpty();
                nothing.Text.Should().Contain($"Não achamos “{query}” no catálogo do bar. Tente só o nome da música ou do artista.");
            }
        }

        // E só a página diz o que o bar toca: o trecho entra no lugar do anterior a cada letra
        (await phone.GetAsync(Buscar)).Text.Should().Contain("Este bar toca: Rock · Blues e jazz");
        (await phone.GetAsync($"{Buscar}?q=batucada")).Text.Should().Contain("Este bar toca: Rock · Blues e jazz");
        (await phone.GetAsync($"{Buscar}/trecho?q=batucada")).Text.Should().NotContain("Este bar toca");
    }

    [Theory]
    [MemberData(nameof(Refused))]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task O_samba_e_recusado_por_qualquer_caminho_e_o_rock_entra(string path, bool externalSongsOfAnyGenre)
    {
        // Dado um envio que a comanda 12 preparou quando o bar tocava de tudo
        using var youtube = new ScriptedYouTube();
        await using var site = await OpenAsync(youtube);
        using var phone = await site.EnterAsync(12);
        var sending = await Paths[path](site, phone);
        (await site.QueueAsync()).Next.Should().BeEmpty();

        // Quando o bar passa a tocar só rock e ela envia, então é recusada, e nada entra na fila
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock, externalSongsOfAnyGenre);
        (await phone.SendAsync(sending.Address, sending.Fields)).ShouldRefuse(QueueErrors.MediaUnavailable.Message);
        (await site.QueueAsync()).Next.Should().BeEmpty();

        // E o rock entra
        var rock = (await site.SongAsync("Trovoada")).MediaId;
        (await phone.SendAsync(Orders, ("mediaId", rock))).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.WaitingAsync()).Should().Equal("Trovoada");

        // E, com todos os gêneros desmarcados, o mesmo envio vale
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.None);
        (await phone.SendAsync(sending.Address, sending.Fields)).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.WaitingAsync()).Should().Equal("Batucada", "Trovoada");
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task O_samba_que_ja_esperava_continua_na_fila_e_toca()
    {
        // Dado um samba que a comanda 7 já pediu
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(7);
        var waiting = await site.RequestAsync(7, "Batucada", phone.Device);
        var queue = await site.ReadQueueAsync();

        // Quando o bar passa a tocar só rock, então ninguém mais o acha, mas a fila é a mesma
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock);
        (await site.Factory.SearchAsync(site.Rock, "batucada")).Should().BeEmpty();
        (await site.ReadQueueAsync()).Should().Equal(queue);
        (await phone.GetAsync("/b/rock/fila")).ShouldBeOk().Rows(GuestTexts.Next).Should().ContainSingle().Which.Should().Contain("Batucada");

        // E a TV o toca
        using var tv = await site.ConnectTvAsync();
        var now = (await tv.IdleAsync()).Now;
        now.Should().NotBeNull();
        (now.RequestId, now.Title, now.Comanda).Should().Be((waiting.RequestId, "Batucada", 7));
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-03")]
    public async Task A_TV_toca_a_playlist_da_casa_inteira_enquanto_o_celular_so_sugere_o_rock()
    {
        // Dado a playlist da casa com um rock e um samba, num bar de rock com a fila vazia
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock);
        (await phone.GetAsync(Buscar)).ShouldBeOk().Rows(GuestTexts.Suggestions).Should().ContainSingle().Which.Should().Contain("Trovoada");

        // Quando a primeira da casa acaba, então a TV toca a outra, que é samba
        using var tv = await site.ConnectTvAsync();
        var first = (await tv.IdleAsync()).Now;
        first.Should().NotBeNull();
        first.Title.Should().Be("Trovoada");
        site.Factory.Time.Advance(TimeSpan.FromMinutes(3));
        var second = (await tv.EndAsync(first.RequestId)).Now;
        second.Should().NotBeNull();
        second.Title.Should().Be("Batucada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task Com_genero_escolhido_o_YouTube_some_de_Buscar_e_o_envio_direto_nao_chega_la()
    {
        // Dado um bar com o YouTube em Buscar
        using var youtube = new ScriptedYouTube().Knows(Linked);
        await using var site = await OpenAsync(youtube);
        using var phone = await site.EnterAsync(12);
        await ShouldOfferYouTubeAsync(phone, isOffered: true);

        // Quando ele escolhe um gênero, então somem o botão da busca e o campo do link
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock);
        await ShouldOfferYouTubeAsync(phone, isOffered: false);

        // E quem envia direto é recusado, sem nenhuma chamada (AB-03)
        (await phone.SendAsync(YouTube, ("q", "Boate Azul"))).ShouldRefuse(ExternalShortcuts.Off.Message);
        (await phone.SendAsync(LinkOrders, ("link", LinkShortcuts.LinkTo(Linked.Id)))).ShouldRefuse(ExternalShortcuts.Off.Message);

        // E o link do samba do catálogo não o põe na fila, seja qual for dos dois motivos que a tela diz
        var samba = await phone.SendAsync(LinkOrders, ("link", LinkShortcuts.LinkTo(SambaCode)));
        samba.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        samba.Alerts.Should().ContainSingle().Which.Should().BeOneOf(QueueErrors.MediaUnavailable.Message, ExternalShortcuts.Off.Message);
        (await site.QueueAsync()).Next.Should().BeEmpty();
        youtube.Operations.Should().BeEmpty();

        // E, sem gênero nenhum, tudo volta
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.None);
        await ShouldOfferYouTubeAsync(phone, isOffered: true);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task Aceitando_o_YouTube_a_busca_e_um_link_novo_funcionam_e_a_do_catalogo_segue_o_genero_dela()
    {
        // Dado um bar de rock que aceita músicas do YouTube de qualquer gênero, e uma busca que também traz três do catálogo
        using var youtube = new ScriptedYouTube()
            .Finds("Boate Azul", First, InCatalog(SambaCode), InCatalog(RockCode), InCatalog(WithoutGenreCode), Last)
            .Knows(Linked);
        await using var site = await OpenAsync(youtube);
        using var phone = await site.EnterAsync(12);
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock, externalSongsOfAnyGenre: true);
        await ShouldOfferYouTubeAsync(phone, isOffered: true);

        // Quando a comanda 12 busca, então vê as de fora e o rock: o samba e a sem gênero continuam de fora
        var results = await phone.SearchYouTubeAsync("Boate Azul");
        youtube.Searches.Should().ContainSingle();
        await ShouldListAsync(phone, results, First.Title, "Trovoada", Last.Title);

        // E a de fora entra na fila, pela busca e por um link novo
        var found = (await phone.GetAsync(results)).ValuesOf("mediaId")[0];
        (await phone.SendAsync(Orders, ("mediaId", found), ("busca", KaraokePhone.SearchIn(results)))).Status.Should().Be(HttpStatusCode.SeeOther);
        (await phone.SendAsync(LinkOrders, ("link", LinkShortcuts.LinkTo(Linked.Id)))).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.WaitingAsync()).Should().Equal(First.Title, Linked.Title);

        // E a busca foi guardada inteira: no bar que toca de tudo, a mesma página tem as cinco
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.None);
        await ShouldListAsync(phone, results, First.Title, "Batucada", "Trovoada", "Mormaço", Last.Title);
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task Uma_pagina_de_resultados_antiga_nao_leva_a_pedido_no_bar_que_nao_aceita_o_YouTube()
    {
        // Dado a página de uma busca que a comanda 12 fez quando o bar tocava de tudo
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", First);
        await using var site = await OpenAsync(youtube);
        using var phone = await site.EnterAsync(12);
        var results = await phone.SearchYouTubeAsync("Boate Azul");
        var found = (await phone.GetAsync(results)).ShouldBeOk().ValuesOf("mediaId").Should().ContainSingle().Subject;
        (string, object)[] order = [("mediaId", found), ("busca", KaraokePhone.SearchIn(results))];

        // Quando ele passa a tocar só rock, então a página não abre mais, e o pedido que saiu dela é recusado
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock);
        (await phone.GetAsync(results)).ShouldGoTo(Buscar);
        (await phone.SendAsync(Orders, order)).ShouldRefuse(QueueErrors.MediaUnavailable.Message);
        (await site.QueueAsync()).Next.Should().BeEmpty();

        // E, quando ele aceita o YouTube de qualquer gênero, a mesma página vale, sem outra busca
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock, externalSongsOfAnyGenre: true);
        await ShouldListAsync(phone, results, First.Title);
        (await phone.SendAsync(Orders, order)).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.WaitingAsync()).Should().Equal(First.Title);
        youtube.Searches.Should().ContainSingle();
    }

    /// <summary>O vídeo de uma música da planilha, com o título que o YouTube dá a ele e que a tela não mostra.</summary>
    private static FakeVideo InCatalog(string code) => new(code, "Nome no YouTube");

    /// <summary>Buscar tem, ou não, o botão da busca no YouTube e o campo do link, com um texto que acha e com um que não acha nada.</summary>
    private static async Task ShouldOfferYouTubeAsync(GuestPhone phone, bool isOffered)
    {
        foreach (var query in new[] { "trovoada", "boate" })
        {
            var page = (await phone.GetAsync($"{Buscar}?q={query}")).ShouldBeOk();
            page.Buttons.Where(button => button is KaraokePhone.SearchOutside or "Pedir pelo link")
                .Should().Equal(isOffered ? [KaraokePhone.SearchOutside, "Pedir pelo link"] : []);
            page.ValuesOf("link").Should().HaveCount(isOffered ? 1 : 0);
            (page.Html.Contains(YouTube, StringComparison.Ordinal), page.Html.Contains(LinkOrders, StringComparison.Ordinal))
                .Should().Be((isOffered, isOffered));

            var fragment = (await phone.GetAsync($"{Buscar}/trecho?q={query}")).ShouldBeOk();
            fragment.Buttons.Contains(KaraokePhone.SearchOutside, StringComparer.Ordinal).Should().Be(isOffered);
        }
    }

    /// <summary>A página desta busca no YouTube tem estas músicas, nesta ordem, e mais nenhuma.</summary>
    private static async Task ShouldListAsync(GuestPhone phone, string results, params string[] titles) =>
        (await phone.GetAsync(results)).ShouldBeOk().Songs
            .Should().Equal(titles, (song, title) => song.StartsWith(title, StringComparison.Ordinal));

    private async Task<GuestSite> OpenAsync(ScriptedYouTube? youtube = null)
    {
        var site = await GuestSite.OpenAsync(db, factory =>
        {
            if (youtube is not null)
            {
                factory.UseYouTube(youtube);
            }
        });
        await site.ImportAsync(Songs);
        return site;
    }

    private sealed record Sending(string Address, params (string Name, object Value)[] Fields);
}
