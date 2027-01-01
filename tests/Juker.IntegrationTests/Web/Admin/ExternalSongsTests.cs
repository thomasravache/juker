using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>A caixa "Aceitar músicas do YouTube" do painel e o efeito dela no celular (SPEC-0014, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalSongsTests(PostgresFixture db)
{
    private const string Search = "Não achou? Procurar no YouTube";
    private const string Accept = "Aceitar músicas do YouTube";
    private const string BuscarWithText = "buscar?q=Boate%20Azul";

    private static readonly FakeVideo First = new("primeiro001", "Primeira de Fora");
    private static readonly FakeVideo Second = new("segunda0002", "Segunda de Fora");

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task Desmarcar_desliga_na_hora_so_neste_bar_e_marcar_desfaz()
    {
        using var youtube = new ScriptedYouTube().Finds("Boate Azul", First, Second);
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        var samba = await site.Factory.CreateSambaAsync();
        using var ana = await EnterPanelAsync(site, "rock", "ana");
        using var bia = await EnterPanelAsync(site, "samba", "bia");
        using var phone = await site.EnterAsync(12);
        using var dancer = await site.EnterAsync(12, samba);

        // Dado uma busca da comanda 12, com a primeira música já na fila
        var sent = await phone.SendAsync("/b/rock/youtube", ("q", "Boate Azul"));
        sent.Status.Should().Be(HttpStatusCode.SeeOther, "a busca dá certo. A página diz: {0}", sent.Text);
        var results = sent.Location!;
        var songs = (await phone.GetAsync(results)).ShouldBeOk().ValuesOf("mediaId");
        songs.Should().HaveCount(2);
        (await phone.SendAsync("/b/rock/pedidos", ("mediaId", songs[0]))).Status.Should().Be(HttpStatusCode.SeeOther);
        await ShouldBeCheckedAsync(ana, isChecked: true);

        // Quando a equipe do rock desmarca
        (await ana.SendAsync("/admin/youtube", ("aceitar", "0"))).ShouldGoTo("/admin");

        // Então o botão some só no rock, e a busca e o pedido da outra música são recusados
        await ShouldBeCheckedAsync(ana, isChecked: false);
        await ShouldBeCheckedAsync(bia, isChecked: true);
        (await phone.GetAsync($"/b/rock/{BuscarWithText}")).ShouldBeOk().Buttons.Should().NotContain(Search);
        (await dancer.GetAsync($"/b/samba/{BuscarWithText}")).ShouldBeOk().Buttons.Should().Contain(Search);
        (await phone.SendAsync("/b/rock/youtube", ("q", "Boate Azul"))).ShouldRefuse(ExternalShortcuts.Off.Message);
        (await phone.GetAsync(results)).ShouldGoTo("/b/rock/buscar");
        (await phone.SendAsync("/b/rock/pedidos", ("mediaId", songs[1]))).ShouldRefuse(QueueErrors.MediaUnavailable.Message);

        // E o que já estava na fila continua
        (await site.WaitingAsync()).Should().Equal(First.Title);

        // E outro valor não muda nada
        (await ana.SendAsync("/admin/youtube", ("aceitar", "sim"))).ShouldGoTo("/admin");
        (await ana.SendAsync("/admin/youtube")).ShouldGoTo("/admin");
        await ShouldBeCheckedAsync(ana, isChecked: false);

        // Quando ela marca de novo, então tudo volta
        (await ana.SendAsync("/admin/youtube", ("aceitar", "1"))).ShouldGoTo("/admin");
        await ShouldBeCheckedAsync(ana, isChecked: true);
        (await phone.GetAsync($"/b/rock/{BuscarWithText}")).Buttons.Should().Contain(Search);
        (await phone.GetAsync(results)).ShouldBeOk().Songs.Should().HaveCount(2);
        (await phone.SendAsync("/b/rock/pedidos", ("mediaId", songs[1]))).Status.Should().Be(HttpStatusCode.SeeOther);
        youtube.Searches.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task Desligado_continua_desligado_na_noite_seguinte()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var ana = await EnterPanelAsync(site, "rock", "ana");
        (await site.Factory.IsExternalEnabledAsync(site.Rock)).Should().BeTrue("o bar nasce aceitando");

        (await ana.SendAsync("/admin/youtube", ("aceitar", "0"))).ShouldGoTo("/admin");
        site.Factory.Time.Advance(TimeSpan.FromDays(1));

        (await site.Factory.IsExternalEnabledAsync(site.Rock)).Should().BeFalse();
        (await site.Factory.SearchOutsideAsync(site.Rock, 12, "Boate Azul")).Error.Should().Be(ExternalShortcuts.Off);
        youtube.Operations.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task Sem_sessao_da_equipe_nada_muda()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var ana = await EnterPanelAsync(site, "rock", "ana");
        using var visitor = Browser(site);
        using var phone = await site.EnterAsync(12);

        // Quem não entrou e quem só tem a sessão de cliente vão para a entrada da equipe
        (await visitor.SendAsync("/admin/youtube", ("aceitar", "0"))).ShouldGoTo("/admin/entrar");
        (await phone.SendAsync("/admin/youtube", ("aceitar", "0"))).Location.Should().Be("/admin/entrar");
        await ShouldBeCheckedAsync(ana, isChecked: true);

        // E a mesma chamada, com a sessão, muda
        (await ana.SendAsync("/admin/youtube", ("aceitar", "0"))).ShouldGoTo("/admin");
        await ShouldBeCheckedAsync(ana, isChecked: false);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task Com_limite_0_a_caixa_e_os_controles_somem()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var ana = await EnterPanelAsync(site, "rock", "ana");
        using var phone = await site.EnterAsync(12);
        await ShouldBeCheckedAsync(ana, isChecked: true);

        // Quando o limite vai a 0
        await site.Factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", "0");

        foreach (var address in new[] { "/admin", "/admin/trecho" })
        {
            var panel = (await ana.GetAsync(address)).ShouldBeOk();
            panel.Text.Should().Contain("Pausar pedidos").And.NotContain(Accept);
            panel.Html.Should().NotContain("role=\"checkbox\"");
        }

        var page = (await phone.GetAsync($"/b/rock/{BuscarWithText}")).ShouldBeOk();
        page.Buttons.Should().NotContain(Search);
        page.Text.Should().NotContain("buscas nesta noite");
        (await phone.SendAsync("/b/rock/youtube", ("q", "Boate Azul"))).ShouldRefuse(ExternalShortcuts.Off.Message);
        youtube.Operations.Should().BeEmpty();

        // E com 3, voltam, com o número novo
        await site.Factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", "3");
        await ShouldBeCheckedAsync(ana, isChecked: true);
        (await phone.GetAsync($"/b/rock/{BuscarWithText}")).Text.Should().Contain("Restam 3 de 3 buscas nesta noite.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0057:IT-02")]
    public async Task Com_genero_escolhido_a_caixa_so_aparece_no_bar_que_aceita_qualquer_genero_e_ai_ela_continua_mandando()
    {
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        using var ana = await EnterPanelAsync(site, "rock", "ana");
        using var phone = await site.EnterAsync(12);
        await ShouldBeCheckedAsync(ana, isChecked: true);

        // Quando o bar passa a tocar só rock, então não há o que ligar nem desligar
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock);
        foreach (var address in new[] { "/admin", "/admin/trecho" })
        {
            var panel = (await ana.GetAsync(address)).ShouldBeOk();
            panel.Text.Should().Contain("Pausar pedidos").And.NotContain(Accept);
            panel.Html.Should().NotContain("role=\"checkbox\"");
        }

        // Quando ele aceita o YouTube de qualquer gênero, então a caixa volta, e quem desmarca desliga
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock, externalSongsOfAnyGenre: true);
        await ShouldBeCheckedAsync(ana, isChecked: true);
        (await ana.SendAsync("/admin/youtube", ("aceitar", "0"))).ShouldGoTo("/admin");
        await ShouldBeCheckedAsync(ana, isChecked: false);
        (await phone.GetAsync($"/b/rock/{BuscarWithText}")).ShouldBeOk().Buttons.Should().NotContain(Search);
        (await phone.SendAsync("/b/rock/youtube", ("q", "Boate Azul"))).ShouldRefuse(ExternalShortcuts.Off.Message);
        youtube.Operations.Should().BeEmpty();
    }

    // A página e o trecho ao vivo mostram a mesma caixa.
    private static async Task ShouldBeCheckedAsync(PanelClient panel, bool isChecked)
    {
        foreach (var address in new[] { "/admin", "/admin/trecho" })
        {
            var page = (await panel.GetAsync(address)).ShouldBeOk();
            page.Text.Should().Contain(Accept);
            page.Html.Split("role=\"checkbox\"").Should().HaveCount(2, "há uma caixa só em {0}", address);
            page.Html.Should().Contain($"aria-checked=\"{(isChecked ? "true" : "false")}\"");
        }
    }

    private static async Task<PanelClient> EnterPanelAsync(GuestSite site, string venue, string user)
    {
        var password = await site.Factory.CreateStaffAsync(venue, user, "Gerente");
        var session = await site.Factory.OpenPanelSessionAsync(user, password);
        var panel = Browser(site);
        panel.Http.UseSession(AccessPolicies.Staff, session.Token);
        return panel;
    }

    private static PanelClient Browser(GuestSite site) => new(site.Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = false,
    }));
}
