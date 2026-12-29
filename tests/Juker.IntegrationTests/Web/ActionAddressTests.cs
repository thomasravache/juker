using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Playback;
using Juker.IntegrationTests.Web.Admin;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web;

/// <summary>O endereço de cada ação, no celular e no painel (SPEC-0049, seção 3).</summary>
[Trait("Category", "Integration")]
public sealed class ActionAddressTests(PostgresFixture db)
{
    private const string Search = "/b/rock/buscar";
    private const string Queue = "/b/rock/fila";
    private const string Panel = "/admin";
    private const string Link = "https://youtu.be/abcDEF123_-";

    private const string Settings = SettingsSteps.Address;

    // A tabela da seção 3: cada ação e a tela dela. O {id} é um pedido que espera.
    private static readonly (string Action, string Screen)[] GuestActions =
    [
        ("/b/rock/karaoke", Search), ("/b/rock/youtube", Search), ("/b/rock/pedidos", Search), ("/b/rock/link", Search),
        ("/b/rock/pedidos/{id}/remover", Queue), ("/b/rock/pedidos/{id}/voto", Queue), ("/b/rock/sair", Queue),
    ];

    private static readonly (string Action, string Screen)[] StaffActions =
    [
        ("/admin/pular", Panel), ("/admin/pausar", Panel), ("/admin/continuar", Panel), ("/admin/pedidos", Panel), ("/admin/youtube", Panel),
        ("/admin/fila/{id}/remover", Panel), ("/admin/vetar", Panel), ("/admin/vetar/desfazer", Panel), ("/admin/bloquear", Panel),
        ("/admin/desbloquear", Panel), ("/admin/recomecar", Panel), ("/admin/sair", Panel),
        (SettingsSteps.BringBack, Settings), (SettingsSteps.ChangePassword, Settings), (SettingsSteps.Disconnect, Settings),
    ];

    private static readonly FakeVideo Studio = new("abcDEF123_-", "Boate Azul de Fora");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0049:IT-01")]
    public async Task Aberto_por_GET_leva_a_tela_da_acao_e_nada_muda(bool paused)
    {
        // Dado o bar com a música tocando ou pausada, o que "Pausar" ou "Continuar" mudaria
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var bar = await OpenAsync(youtube);
        if (paused)
        {
            (await bar.Ana.SendAsync("/admin/pausar")).ShouldGoTo(Panel);
        }

        (await bar.Phone.GetAsync(Queue)).ShouldBeOk();
        (await bar.Ana.OpenAsync()).ShouldBeOk();
        var before = await ReadAsync(bar);

        // Quando o cliente e a Ana abrem cada endereço, sozinho e com os dados que a ação usaria
        foreach (var (action, screen) in GuestActions)
        {
            var own = action.EndsWith("/remover", StringComparison.Ordinal);
            var path = action.Replace("{id}", $"{(own ? bar.Own : bar.Waiting).RequestId}", StringComparison.Ordinal);
            foreach (var address in new[] { path, $"{path}?mediaId={bar.Free}&q=evidencias&ligado=1&valor=-1&link={Uri.EscapeDataString(Link)}" })
            {
                var page = await bar.Phone.GetAsync(address);
                page.ShouldGoTo(screen);
                page.Cookies.Should().BeEmpty("{0} não liga o modo nem encerra a sessão", address);
            }

            (await ReadAsync(bar)).Should().Equal(before, "abrir {0} não faz a ação", action);
        }

        foreach (var (action, screen) in StaffActions)
        {
            var path = action.Replace("{id}", $"{bar.Waiting.RequestId}", StringComparison.Ordinal);
            var song = action is "/admin/vetar/desfazer" or SettingsSteps.BringBack ? bar.Banned : bar.Waiting.Media.MediaId;
            foreach (var address in new[] { path, $"{path}?requestId={bar.Playing.RequestId}&mediaId={song}&comanda=40&aceitar=0" })
            {
                (await bar.Ana.GetAsync(address)).ShouldGoTo(screen);
            }

            (await ReadAsync(bar)).Should().Equal(before, "abrir {0} não faz a ação", action);
        }

        // Então as sessões e a TV continuam valendo, a senha é a mesma, e nada foi ao YouTube
        (await bar.Phone.GetAsync(Queue)).ShouldBeOk();
        (await bar.Ana.OpenAsync()).ShouldBeOk();
        (await bar.Tv.IdleAsync()).Now!.RequestId.Should().Be(bar.Playing.RequestId);
        using var again = await bar.Site.EnterAsync();
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0049:IT-01")]
    public async Task Sem_sessao_o_endereco_da_acao_responde_o_mesmo_que_a_tela_dela()
    {
        using var youtube = new ScriptedYouTube();
        await using var bar = await OpenAsync(youtube);
        using var stranger = bar.Site.Phone();
        using var anonymous = bar.Site.Browser();
        var before = await ReadAsync(bar);

        foreach (var (action, screen) in GuestActions)
        {
            (await stranger.GetAsync(screen)).ShouldGoTo("/b/rock");
            (await stranger.GetAsync(action.Replace("{id}", $"{bar.Waiting.RequestId}", StringComparison.Ordinal))).ShouldGoTo("/b/rock");
        }

        foreach (var (action, screen) in StaffActions)
        {
            (await anonymous.GetAsync(screen)).ShouldGoTo("/admin/entrar");
            (await anonymous.GetAsync(action.Replace("{id}", $"{bar.Waiting.RequestId}", StringComparison.Ordinal))).ShouldGoTo("/admin/entrar");
        }

        (await ReadAsync(bar)).Should().Equal(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0049:IT-01")]
    public async Task O_POST_de_cada_acao_do_cliente_continua_fazendo_a_acao()
    {
        using var youtube = new ScriptedYouTube().Knows(Studio);
        await using var bar = await OpenAsync(youtube);
        var (site, phone) = (bar.Site, bar.Phone);

        await phone.SetKaraokeAsync(on: true);
        await phone.OpenSearchAsync(karaoke: true);
        (await phone.GetAsync(await phone.SearchYouTubeAsync("Fio de Cabelo"))).ShouldBeOk();

        var requested = await phone.SendAsync("/b/rock/pedidos", ("mediaId", bar.Free));
        requested.Location.Should().StartWith($"{Queue}?novo=", "o pedido entra. A página diz: {0}", requested.Text);
        var linked = await phone.SendAsync("/b/rock/link", ("link", Link));
        linked.Location.Should().StartWith($"{Queue}?novo=", "o pedido entra. A página diz: {0}", linked.Text);
        (await WaitingAsync(site)).Should().BeEquivalentTo("Boate Azul", "Fio de Cabelo", "Tempo Perdido", Studio.Title);

        (await phone.SendAsync($"/b/rock/pedidos/{bar.Waiting.RequestId}/voto", ("valor", -1))).ShouldGoTo($"{Queue}#pedido-{bar.Waiting.RequestId}");
        (await site.QueueAsync()).Next.Single(item => item.RequestId == bar.Waiting.RequestId).Score.Should().Be(-1);

        (await phone.SendAsync($"/b/rock/pedidos/{bar.Own.RequestId}/remover")).ShouldGoTo(Queue);
        (await WaitingAsync(site)).Should().NotContain("Fio de Cabelo");

        var session = phone.Session!;
        (await phone.SendAsync("/b/rock/sair")).ShouldGoTo("/b/rock");
        (await site.FindGuestAsync(session)).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0049:IT-01")]
    public async Task O_POST_de_cada_acao_do_painel_continua_fazendo_a_acao()
    {
        using var youtube = new ScriptedYouTube();
        await using var bar = await OpenAsync(youtube);
        var (site, ana) = (bar.Site, bar.Ana);

        (await ana.SendAsync("/admin/pausar")).ShouldGoTo("/admin");
        (await site.PlayerAsync()).Paused.Should().BeTrue();
        (await ana.SendAsync("/admin/continuar")).ShouldGoTo("/admin");
        (await site.PlayerAsync()).Paused.Should().BeFalse();
        (await ana.SendAsync("/admin/pedidos", ("aceitar", 0))).ShouldGoTo("/admin");
        (await site.QueueAsync()).AcceptingRequests.Should().BeFalse();
        (await ana.SendAsync("/admin/youtube", ("aceitar", 0))).ShouldGoTo("/admin");
        (await site.Factory.IsExternalEnabledAsync(site.Rock)).Should().BeFalse();

        (await ana.SendAsync("/admin/bloquear", ("comanda", 41))).ShouldGoTo("/admin");
        (await site.ReadStateAsync(site.Rock)).Should().Contain("bloqueadas: 40, 41");
        (await ana.SendAsync("/admin/desbloquear", ("comanda", 41))).ShouldGoTo("/admin");
        (await site.ReadStateAsync(site.Rock)).Should().Contain("bloqueadas: 40");

        (await ana.SendAsync($"/admin/fila/{bar.Own.RequestId}/remover")).ShouldGoTo("/admin");
        (await WaitingAsync(site)).Should().Equal("Boate Azul");
        (await ana.SendAsync("/admin/pular", ("requestId", bar.Playing.RequestId))).ShouldGoTo("/admin");
        await site.ShouldPlayAsync("Boate Azul");
        (await ana.SendAsync("/admin/vetar", ("mediaId", bar.Waiting.Media.MediaId), ("requestId", bar.Waiting.RequestId)))
            .ShouldGoTo($"/admin?vetada={bar.Waiting.Media.MediaId}");
        await site.ShouldPlayAsync(null);
        (await site.PlayableAsync()).Should().NotContain("Boate Azul");
        (await ana.SendAsync("/admin/vetar/desfazer", ("mediaId", bar.Waiting.Media.MediaId))).ShouldGoTo("/admin");
        (await site.PlayableAsync()).Should().Contain("Boate Azul").And.NotContain("Zombie");
        (await ana.SendAsync(SettingsSteps.BringBack, ("mediaId", bar.Banned))).ShouldGoTo($"{SettingsSteps.Address}?feito=musica");
        (await site.PlayableAsync()).Should().Contain("Zombie");

        (await ana.SendAsync("/admin/recomecar")).ShouldGoTo("/admin");
        (await site.FindGuestAsync(bar.Phone.Session!)).Should().BeNull();
        (await ana.SendAsync(SettingsSteps.Disconnect)).ShouldGoTo($"{SettingsSteps.Address}?feito=tv");
        (await site.PlayerAsync()).Connected.Should().BeFalse();
        (await ana.SendAsync(SettingsSteps.ChangePassword, ("atual", site.Password))).ShouldShowNewPassword();
        (await ana.SendAsync("/admin/sair")).ShouldGoTo("/admin/entrar");
        (await ana.OpenAsync()).ShouldGoTo("/admin/entrar");
    }

    /// <summary>Tudo o que uma ação muda: o banco inteiro e o que o painel lê dos módulos.</summary>
    private static async Task<IReadOnlyList<string>> ReadAsync(OpenBar bar) =>
        [.. await bar.Site.ReadStateAsync(bar.Site.Rock), .. await bar.Site.Factory.ReadDatabaseAsync()];

    private static async Task<IEnumerable<string>> WaitingAsync(AdminSite site) =>
        (await site.QueueAsync()).Next.Select(item => item.Media.Title);

    /// <summary>
    /// A 12 dentro do bar, "Evidências" tocando na TV, um pedido da 7 e um da 12 esperando, "Zombie" vetada, a 40 bloqueada e a Ana
    /// no painel. "Tempo Perdido" ninguém pediu.
    /// </summary>
    private async Task<OpenBar> OpenAsync(ScriptedYouTube youtube)
    {
        var site = await AdminSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Fio de Cabelo", "Tempo Perdido", "Zombie"]);
        var banned = (await site.SongAsync("Zombie")).MediaId;
        await site.Factory.SetBannedAsync(site.Rock, banned, banned: true);
        var phone = site.Phone();
        (await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", (await site.PinAsync()).Code))).ShouldGoTo(Search);
        var playing = await site.RequestAsync(30, "Evidências");
        var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var ana = await site.EnterAsync();
        (await ana.SendAsync("/admin/bloquear", ("comanda", 40))).ShouldGoTo("/admin");
        return new OpenBar(site, phone, ana, tv)
        {
            Playing = playing,
            Waiting = await site.RequestAsync(7, "Boate Azul"),
            Own = await site.RequestAsync(12, "Fio de Cabelo", device: phone.Device),
            Free = (await site.SongAsync("Tempo Perdido")).MediaId,
            Banned = banned,
        };
    }

    private sealed record OpenBar(AdminSite Site, GuestPhone Phone, PanelClient Ana, TvClient Tv) : IAsyncDisposable
    {
        public required QueueItem Playing { get; init; }

        public required QueueItem Waiting { get; init; }

        public required QueueItem Own { get; init; }

        public required Guid Free { get; init; }

        public required Guid Banned { get; init; }

        public ValueTask DisposeAsync()
        {
            Phone.Dispose();
            Ana.Dispose();
            Tv.Dispose();
            return Site.DisposeAsync();
        }
    }
}
