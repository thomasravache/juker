using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>A página "Resumo da noite", com a noite de exemplo no rock e o relógio às 09:00 do dia seguinte (SPEC-0039).</summary>
[Trait("Category", "Integration")]
public sealed class NightTests(PostgresFixture db)
{
    private const string Address = "/admin/noite";
    private const string SignIn = "/admin/entrar";
    private const string SilenceNote = "Conta o tempo entre uma música e a seguinte, quando passa de 10 segundos.";
    private const string StalledNote = "Pausa, propaganda, internet ou Juker fora do ar.";

    private const string ExampleLines =
        "Comandas que entraram 3 Comandas que pediram 2 (67% das que entraram) Pedidos 6 Tocadas 2 Puladas 1 Tiradas pelo bar 1 Falharam 1 "
        + $"Da casa 2 Maior silêncio 2 min 40 s Silêncio no total 2 min 55 s {SilenceNote} Música parada no meio Nenhum {StalledNote}";

    private const string EmptyLines =
        "Comandas que entraram 0 Comandas que pediram 0 Pedidos 0 Tocadas 0 Puladas 0 Tiradas pelo bar 0 Falharam 0 "
        + $"Da casa 0 Maior silêncio Nenhum Silêncio no total Nenhum {SilenceNote} Música parada no meio Nenhum {StalledNote}";

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-06")]
    public async Task Ana_ve_a_noite_que_acabou_e_nada_diz_quem_pediu()
    {
        await using var site = await GuestSite.OpenAsync(db);
        var night = await PrepareAsync(site);
        using var ana = await EnterAsync(site, "rock", "ana");

        // Também com o endereço apontando para outro bar: vale o da sessão
        foreach (var address in new[] { Address, $"{Address}?venue=samba&slug=samba" })
        {
            var page = (await ana.GetAsync(address)).ShouldBeOk();
            page.Text.Should().Contain("Resumo da noite").And.Contain("terça-feira, 01/01/2030").And.Contain(ExampleLines);
            page.Section("Mais pedidas").Should().Match(
                "Mais pedidas*Evidências*Chitãozinho & Xororó*2 pedidos*Boate Azul*Bruno & Marrone*1 pedido*Fio de Cabelo*Chitãozinho & Xororó*"
                + "1 pedido*Telefone Mudo*Trio Parada Dura*1 pedido*Pense em Mim*Leandro & Leonardo*1 pedido");
            page.Section("Procuraram e não acharam").Should()
                .Match("Procuraram e não acharam*legiao urbana*2 vezes*raca negra karaoke*1 vez");

            page.Html.Should().NotContainEquivalentOf("comanda 12");
            foreach (var device in night.Devices)
            {
                page.Html.Should().NotContainEquivalentOf(device.ToString("D")).And.NotContainEquivalentOf(device.ToString("N"));
            }
        }

        // E "Agora" leva para lá
        (await ana.OpenAsync()).ShouldBeOk().Html.Should().MatchRegex("<a\\b[^>]*href=\"/admin/noite\"[^>]*>");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-06")]
    public async Task Da_para_ver_30_noites_e_a_data_que_nao_serve_volta_ao_resumo()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await PrepareAsync(site);
        using var ana = await EnterAsync(site, "rock", "ana");

        // A escolhida abre com os números dela
        (await ana.GetAsync($"{Address}?data=2030-01-01")).ShouldBeOk().Text.Should().Contain(ExampleLines);

        // A atual e a mais antiga abrem vazias, cada uma sem o link que sairia da faixa
        var current = (await ana.GetAsync($"{Address}?data=2030-01-02")).ShouldBeOk();
        current.Text.Should().Contain("quarta-feira, 02/01/2030").And.Contain(EmptyLines)
            .And.Contain("Nenhum pedido nesta noite.").And.Contain("Nenhuma busca sem resultado nesta noite.")
            .And.Contain("Noite anterior").And.NotContain("Noite seguinte");
        var oldest = (await ana.GetAsync($"{Address}?data=2029-12-04")).ShouldBeOk();
        oldest.Text.Should().Contain("terça-feira, 04/12/2029").And.Contain(EmptyLines)
            .And.Contain("Noite seguinte").And.NotContain("Noite anterior");

        // Fora da faixa ou em outro formato; a vazia também não é uma data
        foreach (var date in new[] { "2029-12-03", "2030-01-03", "ontem", "01/01/2030", "" })
        {
            (await ana.GetAsync($"{Address}?data={date}")).ShouldGoTo(Address);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-06")]
    public async Task Cada_equipe_ve_o_proprio_bar_e_quem_nao_e_da_equipe_vai_para_a_entrada()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await PrepareAsync(site);
        var samba = (await site.Factory.FindVenueAsync("samba"))!;

        // Bia, do samba, vê zeros
        using var bia = await EnterAsync(site, "samba", "bia");
        (await bia.GetAsync(Address)).ShouldBeOk().Text.Should().Contain("terça-feira, 01/01/2030").And.Contain(EmptyLines)
            .And.NotContain("Evidências").And.NotContain("legiao urbana");

        // Sem sessão, e com a de uma comanda que entrou no samba agora, a página não abre
        using var nobody = Browser(site);
        await ShouldAskToSignInAsync(nobody);
        using var guest = Browser(site);
        guest.Http.UseSession(AccessPolicies.Guest, await OpenGuestSessionAsync(site, samba));
        await ShouldAskToSignInAsync(guest);
    }

    private static async Task ShouldAskToSignInAsync(PanelClient browser)
    {
        var page = await browser.GetAsync(Address);
        page.Status.Should().Be(HttpStatusCode.SeeOther);
        page.Location.Should().Be(SignIn);
        page.Html.Should().NotContain("Resumo da noite");
    }

    private static async Task<ExampleNight> PrepareAsync(GuestSite site)
    {
        var night = await ExampleNight.PlayAsync(site);
        await night.FinishAsync();
        await site.Factory.CreateSambaAsync();
        night.MoveTo("09:00:00", day: 2);
        return night;
    }

    private static async Task<PanelClient> EnterAsync(GuestSite site, string slug, string userName)
    {
        var password = await site.Factory.CreateStaffAsync(slug, userName, userName);
        var session = await site.Factory.OpenPanelSessionAsync(userName, password);
        var panel = Browser(site);
        panel.Http.UseSession(AccessPolicies.Staff, session.Token);
        return panel;
    }

    private static async Task<string> OpenGuestSessionAsync(GuestSite site, VenueInfo venue)
    {
        var attempt = new EntryAttempt(venue.Id, 12, (await site.PinAsync(venue)).Code, Guid.NewGuid(), GuestSite.Network);
        var entered = await site.CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.EnterAsync(attempt, ct));
        entered.Error.Should().BeNull();
        return entered.Value.Token;
    }

    private static PanelClient Browser(GuestSite site) => new(site.Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("http://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = false,
    }));
}
