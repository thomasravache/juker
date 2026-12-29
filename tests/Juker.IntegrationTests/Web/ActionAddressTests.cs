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
    private const string Link = "https://youtu.be/abcDEF123_-";

    private static readonly FakeVideo Studio = new("abcDEF123_-", "Boate Azul de Fora");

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
