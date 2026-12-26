using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>A equipe de um bar não vê nem muda o outro.</summary>
[Trait("Category", "Integration")]
public sealed class VenueSeparationTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0023:IT-09")]
    public async Task Ana_do_rock_com_o_pedido_e_a_musica_do_samba_nao_muda_a_fila_de_nenhum_dos_dois()
    {
        await using var site = await AdminSite.OpenAsync(db);
        var samba = await OpenBothAsync(site);
        var before = await site.ReadStateAsync(samba);
        var queue = await site.QueueAsync(samba);
        using var ana = await site.EnterAsync();

        // Quando a Ana manda o que tirou da tela do samba, com o bar dele a mais
        foreach (var item in new[] { queue.Next[0], queue.Now! })
        {
            (await SendAsync(ana, samba, $"/admin/fila/{item.RequestId}/remover")).ShouldRefuse("Esse pedido não existe.");
            (await SendAsync(ana, samba, "/admin/pular", ("requestId", item.RequestId))).ShouldGoTo("/admin");
            (await SendAsync(ana, samba, "/admin/vetar", ("mediaId", item.Media.MediaId), ("requestId", item.RequestId)))
                .ShouldGoTo($"/admin?vetada={item.Media.MediaId}");
        }

        // Então o samba está como antes, inclusive na busca: o veto vale só no rock, que segue tocando
        (await site.ReadStateAsync(samba)).Should().Equal(before);
        await site.ShouldPlayAsync("Rock que toca", "Rock que espera", "Rock que resta");
        (await site.PlayableAsync()).Should().BeEquivalentTo("Rock que toca", "Rock que espera", "Rock que resta");

        // E desfazer no rock não mexe no veto que o samba fez
        await site.Factory.SetBannedAsync(samba, queue.Now!.Media.MediaId, banned: true);
        (await SendAsync(ana, samba, "/admin/vetar/desfazer", ("mediaId", queue.Now.Media.MediaId))).ShouldGoTo("/admin");
        (await site.PlayableAsync()).Should().Contain("Samba que toca");
        (await site.PlayableAsync(samba)).Should().NotContain("Samba que toca");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-09")]
    public async Task Com_os_dados_do_rock_cada_acao_vale_no_rock_mesmo_com_o_samba_escrito_no_formulario()
    {
        await using var site = await AdminSite.OpenAsync(db);
        var samba = await OpenBothAsync(site);
        var before = await site.ReadStateAsync(samba);
        var queue = await site.QueueAsync();
        var (second, third) = (queue.Next[0], queue.Next[1]);
        using var ana = await site.EnterAsync();

        (await SendAsync(ana, samba, "/admin/pausar")).ShouldGoTo("/admin");
        (await ana.OpenAsync()).Text.Should().Contain("Música pausada");
        (await SendAsync(ana, samba, "/admin/continuar")).ShouldGoTo("/admin");
        (await SendAsync(ana, samba, $"/admin/fila/{second.RequestId}/remover")).ShouldGoTo("/admin");
        await site.ShouldPlayAsync("Rock que toca", "Rock que resta");
        (await SendAsync(ana, samba, "/admin/pular", ("requestId", queue.Now!.RequestId))).ShouldGoTo("/admin");
        await site.ShouldPlayAsync("Rock que resta");
        (await SendAsync(ana, samba, "/admin/vetar", ("mediaId", third.Media.MediaId), ("requestId", third.RequestId)))
            .ShouldGoTo($"/admin?vetada={third.Media.MediaId}");
        await site.ShouldPlayAsync(null);
        (await SendAsync(ana, samba, "/admin/pedidos", ("aceitar", 0))).ShouldGoTo("/admin");
        (await SendAsync(ana, samba, "/admin/bloquear", ("comanda", 7))).ShouldGoTo("/admin");
        (await SendAsync(ana, samba, "/admin/bloquear", ("comanda", 12))).ShouldGoTo("/admin");
        (await SendAsync(ana, samba, "/admin/desbloquear", ("comanda", 12))).ShouldGoTo("/admin");
        (await SendAsync(ana, samba, "/admin/recomecar")).ShouldGoTo("/admin");

        // Então a tela dela mostra só o rock, peça ela qual bar pedir, e o samba está como antes
        var refused = (await SendAsync(ana, samba, "/admin/bloquear", ("comanda", ""))).ShouldRefuse("Comanda inválida.");
        refused.Section("Comandas bloqueadas").Should().MatchRegex(@"\b7\b").And.NotContain("12");
        var address = $"venue={samba.Id.Value}&venueId={samba.Id.Value}&slug={samba.Slug}";
        var page = (await ana.GetAsync($"/admin?{address}")).ShouldBeOk();
        var fragment = (await ana.GetAsync($"/admin/trecho?{address}")).ShouldBeOk();
        page.Text.Should().Contain("Bar do Rock");
        foreach (var shown in new[] { refused, page, fragment })
        {
            shown.Text.Should().Contain("Pedidos pausados.").And.NotContain("Samba");
        }

        (await site.ReadStateAsync(samba)).Should().Equal(before);
    }

    /// <summary>Os dois bares com a TV ligada e a comanda 12 tocando; a 7 espera em cada um e a 30, só no rock.</summary>
    private static async Task<VenueInfo> OpenBothAsync(AdminSite site)
    {
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        await site.AddSongsAsync(["Rock que toca", "Rock que espera", "Rock que resta"]);
        await site.AddSongsAsync(["Samba que toca", "Samba que espera"], venue: samba);
        foreach (var (bar, title) in new[] { (site.Rock, "Rock que toca"), (samba, "Samba que toca") })
        {
            await site.RequestAsync(12, title, bar);
            using var tv = await site.ConnectTvAsync(bar);
            await tv.IdleAsync();
        }

        await site.RequestAsync(7, "Rock que espera");
        await site.RequestAsync(30, "Rock que resta");
        await site.RequestAsync(7, "Samba que espera", samba);
        return samba;
    }

    /// <summary>Envia com o bar do outro em três campos a mais.</summary>
    private static Task<PanelPage> SendAsync(PanelClient ana, VenueInfo other, string path, params (string, object)[] fields) =>
        ana.SendAsync(path, [.. fields, ("venue", other.Id.Value), ("venueId", other.Id.Value), ("slug", other.Slug)]);
}
