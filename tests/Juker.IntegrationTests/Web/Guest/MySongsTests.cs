using System.Globalization;
using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>A tela Minhas e "Pedir de novo", com os módulos de verdade (SPEC-0041, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class MySongsTests(PostgresFixture db)
{
    private const string Address = "/b/rock/minhas";
    private const string Title = "Minhas músicas";
    private const string Subtitle = "O que este aparelho pediu aqui nos últimos 30 dias.";
    private const string Again = "Pedir de novo";
    private const string SearchField = "Buscar música ou artista";
    private const string Song = "Evidências";

    // Cada recusa: o que acontece no bar depois do primeiro pedido e o que a desfaz.
    private static readonly Dictionary<string, Refusal> Refusals = new(StringComparer.Ordinal)
    {
        ["pedidos pausados"] = new(
            QueueErrors.RequestsPaused, (site, _, _) => site.AcceptRequestsAsync(false), (site, _) => site.AcceptRequestsAsync(true)),
        ["comanda bloqueada"] = new(QueueErrors.ComandaBlocked, (site, _, _) => site.BlockAsync(12), (site, _) => site.UnblockAsync(12)),
        ["vetada"] = new(
            QueueErrors.MediaUnavailable,
            (site, _, song) => site.Factory.SetBannedAsync(site.Rock, song, banned: true),
            (site, song) => site.Factory.SetBannedAsync(site.Rock, song, banned: false)),
        ["tocada há pouco"] = new(
            QueueErrors.RecentlyPlayed,
            async (site, phone, _) =>
            {
                var played = await site.RequestAsync(12, Song, phone.Device);
                using var tv = await site.ConnectTvAsync();
                await tv.IdleAsync();
                site.Factory.Time.Advance(TimeSpan.FromMinutes(3));
                await tv.EndAsync(played.RequestId);
            },
            (site, _) =>
            {
                site.Factory.Time.Advance(TimeSpan.FromHours(1));
                return Task.CompletedTask;
            }),
        ["4ª da comanda"] = new(
            QueueErrors.ComandaLimit("3 músicas"),
            async (site, phone, _) =>
            {
                await site.RequestAsync(12, "Boate Azul", phone.Device);
                await site.RequestAsync(12, "Fio de Cabelo", phone.Device);
                await site.RequestAsync(12, "Pense em Mim");
            },
            async (site, _) => await site.RemoveOwnAsync((await site.QueueAsync()).Next[0])),
    };

    public static TheoryData<string> Reasons => [.. Refusals.Keys];

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-03")]
    public async Task Cada_aparelho_ve_so_o_que_pediu_e_o_que_da_para_fazer_com_cada_musica()
    {
        // Dado três músicas do aparelho A (livre, tocando e na fila), uma do B, da mesma comanda, e os pedidos pausados
        const string Hostile = "<script>alert(1)</script>";
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync([Hostile, "Boate Azul", Song, "Pense em Mim"]);
        using var phone = await site.EnterAsync(12);
        await RequestAndRemoveAsync(site, phone, Hostile);
        await site.RequestAsync(12, "Boate Azul", phone.Device);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        site.Factory.Time.Advance(TimeSpan.FromMinutes(1));
        await site.RequestAsync(12, Song, phone.Device);
        site.Factory.Time.Advance(TimeSpan.FromMinutes(1));
        var friend = Guid.NewGuid();
        await site.RequestAsync(12, "Pense em Mim", friend);
        await site.AcceptRequestsAsync(false);

        // Quando A abre a tela com o aparelho do B no endereço
        var page = (await phone.GetAsync($"{Address}?deviceId={friend}")).ShouldBeOk();

        // Então vê só as próprias, da mais nova para a mais antiga
        page.Songs.Should().HaveCount(3);
        page.Songs[0].Should().Contain(Song).And.EndWith("Na fila");
        page.Songs[1].Should().Contain("Boate Azul").And.EndWith("Tocando agora");
        page.Songs[2].Should().ContainAll(Hostile, GuestSite.Artist, "Clipe", "3:00", Again);
        page.Buttons.Where(button => button.StartsWith("Pedir", StringComparison.Ordinal)).Should().ContainSingle().Which.Should().StartWith(Again);
        page.Html.Should().NotContain("<script>");
        page.Text.Should().ContainAll(
            "Bar do Rock", "Comanda 12", "Sair", Title, Subtitle, QueueErrors.RequestsPaused.Message, "Vídeos do YouTube");

        // E a navegação tem as três telas em todas elas
        foreach (var address in new[] { Address, "/b/rock/buscar", "/b/rock/fila" })
        {
            var tabs = (await phone.GetAsync(address)).ShouldBeOk();
            (tabs.LinkTo("Buscar"), tabs.LinkTo("Fila"), tabs.LinkTo("Minhas")).Should().Be(("/b/rock/buscar", "/b/rock/fila", Address), "é a navegação de {0}", address);
        }

        // E a comanda bloqueada vê a lista, sem nenhum botão de pedir
        await site.BlockAsync(12);
        var blocked = (await phone.GetAsync(Address)).ShouldBeOk();
        blocked.Songs.Should().HaveCount(3);
        blocked.Text.Should().Contain(QueueErrors.ComandaBlocked.Message);
        blocked.Buttons.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-03")]
    public async Task A_tela_mostra_no_maximo_50_musicas()
    {
        await using var site = await GuestSite.OpenAsync(db);
        string[] titles = [.. Enumerable.Range(1, 51).Select(number => string.Create(CultureInfo.InvariantCulture, $"Canção {number:D2}"))];
        await site.AddSongsAsync(titles);
        using var phone = await site.EnterAsync(12);
        foreach (var title in titles)
        {
            await RequestAndRemoveAsync(site, phone, title);
        }

        var page = (await phone.GetAsync(Address)).ShouldBeOk();

        page.Songs.Should().HaveCount(50);
        page.Songs[0].Should().Contain("Canção 51");
        page.Songs[^1].Should().Contain("Canção 02");
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-04")]
    public async Task O_mesmo_Pedir_de_novo_duas_vezes_vira_um_pedido_so()
    {
        // Dado uma música que o aparelho já pediu
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync([Song]);
        using var phone = await site.EnterAsync(12);
        await RequestAndRemoveAsync(site, phone, Song);
        (await phone.GetAsync(Address)).ShouldBeOk().ValuesOf("origem").Should().Equal("minhas");

        // Quando ele envia o formulário duas vezes
        var first = await AskAgainAsync(site, phone);
        var second = await AskAgainAsync(site, phone);

        // Então há um pedido só, e as duas respostas levam a ele
        var request = (await site.QueueAsync()).Next.Should().ContainSingle().Subject;
        (request.Comanda, request.DeviceId, request.Media.Title).Should().Be((12, phone.Device, Song));
        var address = $"/b/rock/fila?novo={request.RequestId}";
        first.ShouldGoTo(address);
        second.ShouldGoTo(address);
        (await phone.GetAsync(address)).ShouldBeOk().Text.Should().Contain("Pedido feito! É a 1ª da fila.");
    }

    [Theory]
    [MemberData(nameof(Reasons))]
    [Trait("Spec", "SPEC-0041:IT-04")]
    public async Task Pedir_de_novo_recusado_volta_para_Minhas_e_so_ele(string reason)
    {
        // Dado uma música que o aparelho já pediu e o motivo da recusa
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync([Song, "Boate Azul", "Fio de Cabelo", "Pense em Mim"]);
        using var phone = await site.EnterAsync(12);
        await RequestAndRemoveAsync(site, phone, Song);
        var (error, arrange, undo) = Refusals[reason];
        var song = (await site.SongAsync(Song)).MediaId;
        await arrange(site, phone, song);
        var queue = await site.ReadQueueAsync();

        // Quando ele pede de novo, então "Minhas" volta com o texto do módulo no alto
        var refused = await SendAsync("minhas");
        refused.ShouldRefuse(error.Message);
        refused.Text.Should().ContainAll(Title, Subtitle).And.NotContain(SearchField);
        refused.Text.IndexOf(error.Message, StringComparison.Ordinal)
            .Should().BeLessThan(refused.Text.IndexOf(Subtitle, StringComparison.Ordinal), "o erro fica no alto");
        refused.Songs.Should().Contain(row => row.Contains(Song, StringComparison.Ordinal));

        // E com outra origem a recusa aparece na busca, como sempre
        var elsewhere = await SendAsync("xyz");
        elsewhere.ShouldRefuse(error.Message);
        elsewhere.Text.Should().Contain(SearchField).And.NotContain(Title);
        elsewhere.ValuesOf("q").Should().Contain("evidencias");
        (await site.ReadQueueAsync()).Should().Equal(queue);

        // E, sem o motivo, o mesmo envio entra
        await undo(site, song);
        (await SendAsync("minhas")).Status.Should().Be(HttpStatusCode.SeeOther);
        (await site.WaitingAsync()).Should().Contain(Song);

        Task<GuestPage> SendAsync(string origin) =>
            phone.SendAsync("/b/rock/pedidos", ("mediaId", song), ("q", "evidencias"), ("origem", origin));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [Trait("Spec", "SPEC-0041:IT-04")]
    public async Task Sem_musica_que_se_entenda_a_recusa_tambem_volta_para_Minhas(string? mediaId)
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync([Song]);
        using var phone = await site.EnterAsync(12);
        await RequestAndRemoveAsync(site, phone, Song);

        var refused = mediaId is null
            ? await phone.SendAsync("/b/rock/pedidos", ("origem", "minhas"))
            : await phone.SendAsync("/b/rock/pedidos", ("mediaId", mediaId), ("origem", "minhas"));

        refused.ShouldRefuse(QueueErrors.MediaNotFound.Message);
        refused.Text.Should().ContainAll(Title, Subtitle).And.NotContain(SearchField);
        refused.Songs.Should().ContainSingle().Which.Should().Contain(Song);
        (await site.QueueAsync()).Next.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-04")]
    public async Task Com_a_busca_do_YouTube_junto_a_recusa_volta_para_Minhas()
    {
        // Dado uma busca no YouTube desta comanda, uma música que o aparelho já pediu e os pedidos pausados
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", new FakeVideo("estudio0002", "Boate Azul de Fora"));
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        await site.AddSongsAsync([Song]);
        using var phone = await site.EnterAsync(12);
        await RequestAndRemoveAsync(site, phone, Song);
        var song = (await site.SongAsync(Song)).MediaId;
        var results = (await phone.SendAsync("/b/rock/youtube", ("q", "Boate Azul"))).Location!;
        var search = results[(results.LastIndexOf('/') + 1)..];
        await site.AcceptRequestsAsync(false);

        // Quando o pedido leva só a busca, então volta a página dela: a busca vale
        var fromSearch = await phone.SendAsync("/b/rock/pedidos", ("mediaId", song), ("busca", search));
        fromSearch.ShouldRefuse(QueueErrors.RequestsPaused.Message);
        fromSearch.Text.Should().Contain("“Boate Azul” no YouTube");

        // E, quando diz também que saiu de "Minhas", é para lá que volta
        var refused = await phone.SendAsync("/b/rock/pedidos", ("mediaId", song), ("busca", search), ("origem", "minhas"));
        refused.ShouldRefuse(QueueErrors.RequestsPaused.Message);
        refused.Text.Should().ContainAll(Title, Subtitle).And.NotContain("“Boate Azul” no YouTube");
        refused.Songs.Should().ContainSingle().Which.Should().Contain(Song);
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-05")]
    public async Task So_quem_entrou_neste_bar_abre_Minhas()
    {
        // Dado os bares rock e samba, com uma música pedida no rock
        await using var site = await GuestSite.OpenAsync(db);
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        await site.AddSongsAsync([Song]);
        using var stranger = site.Phone();
        using var visitor = await site.EnterAsync(12, samba);
        using var phone = await site.EnterAsync(12);
        await RequestAndRemoveAsync(site, phone, Song);

        // Então quem não entrou e quem está no samba vão para a entrada, sem música nenhuma na resposta
        (await stranger.GetAsync(Address)).ShouldGoTo("/b/rock");
        (await visitor.GetAsync(Address)).ShouldGoTo("/b/rock");

        // E quem entrou no rock vê a sua
        (await phone.GetAsync(Address)).ShouldBeOk().Songs.Should().ContainSingle().Which.Should().Contain(Song);
    }

    private static async Task<GuestPage> AskAgainAsync(GuestSite site, GuestPhone phone) =>
        await phone.SendAsync("/b/rock/pedidos", ("mediaId", (await site.SongAsync(Song)).MediaId), ("origem", "minhas"));

    // Um pedido que sai da fila: a música fica livre, e o relógio anda para o próximo vir depois.
    private static async Task RequestAndRemoveAsync(GuestSite site, GuestPhone phone, string title)
    {
        await site.RemoveOwnAsync(await site.RequestAsync(12, title, phone.Device));
        site.Factory.Time.Advance(TimeSpan.FromMinutes(1));
    }

    private sealed record Refusal(Error Error, Func<GuestSite, GuestPhone, Guid, Task> Arrange, Func<GuestSite, Guid, Task> Undo);
}
