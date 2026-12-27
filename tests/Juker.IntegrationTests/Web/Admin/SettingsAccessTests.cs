using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Security;
using Juker.IntegrationTests.Venues;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Quem pode mexer nos ajustes, em que bar, e o que um nome malvado faz (SPEC-0040, seção 6.2).</summary>
[Trait("Category", "Integration")]
public sealed class SettingsAccessTests(PostgresFixture db)
{
    private const string SignIn = "/admin/entrar";
    private const string Hostile = "<script>alert(1)</script>";

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-07")]
    public async Task Sem_sessao_da_equipe_as_cinco_rotas_levam_a_entrar_e_com_ela_funcionam()
    {
        // Dado uma música vetada, a TV conectada e alguém que entrou pela comanda 12
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Zombie"]);
        var zombie = await site.SongAsync("Zombie");
        await site.Factory.SetBannedAsync(site.Rock, zombie.MediaId, banned: true);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        using var anonymous = site.Browser();
        using var customer = site.Browser();
        customer.Http.UseSession(AccessPolicies.Guest, (await site.EnterAsGuestAsync(12, (await site.PinAsync()).Pass)).Value.Token);
        var before = await site.Factory.ReadSettingsAsync("rock");
        var actions = InvasionOf(site, zombie.MediaId);

        // Quando quem não é da equipe chama as cinco, então cada uma leva a entrar e nada muda
        foreach (var browser in new[] { anonymous, customer })
        {
            using var page = await browser.Http.GetAsync(new Uri(SettingsSteps.Address, UriKind.Relative), TestContext.Current.CancellationToken);
            await page.ShouldAskToEnterAsync(SignIn);
            foreach (var (path, fields) in actions)
            {
                using var refused = await browser.PostAsync(path, fields);
                await refused.ShouldAskToEnterAsync(SignIn);
            }
        }

        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);
        (await site.PlayableAsync()).Should().BeEmpty();
        (await site.PlayerAsync()).Connected.Should().BeTrue();

        // E com a sessão da Ana, que entra com a senha de antes, as cinco fazem o que dizem
        using var ana = await site.EnterAsync();
        await ana.OpenSettingsAsync();
        (await ana.SendAsync(SettingsSteps.Address, RenamedTo("Bar Novo"))).ShouldBeSaved();
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before with { Name = "Bar Novo" });
        (await ana.SendAsync(SettingsSteps.BringBack, ("mediaId", zombie.MediaId))).ShouldGoTo($"{SettingsSteps.Address}?feito=musica");
        (await site.PlayableAsync()).Should().Equal("Zombie");
        (await ana.SendAsync(SettingsSteps.Disconnect)).ShouldGoTo($"{SettingsSteps.Address}?feito=tv");
        await tv.ShouldBeRefusedAsync();
        var password = (await ana.SendAsync(SettingsSteps.ChangePassword, ("atual", site.Password))).ShouldShowNewPassword();
        await site.Factory.OpenSessionAsync(AdminSite.UserName, password);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-07")]
    public async Task Pedido_que_vem_de_outro_site_e_recusado_mesmo_com_a_sessao_da_equipe()
    {
        // Dado a Ana com o painel aberto, uma música vetada e a TV conectada
        await using var site = await AdminSite.OpenAsync(db);
        await site.AddSongsAsync(["Zombie"]);
        var zombie = await site.SongAsync("Zombie");
        await site.Factory.SetBannedAsync(site.Rock, zombie.MediaId, banned: true);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        using var ana = await site.EnterAsync();
        await ana.OpenSettingsAsync();
        var before = await site.Factory.ReadSettingsAsync("rock");

        // Quando outro site manda o navegador dela chamar as quatro ações
        ana.Http.DefaultRequestHeaders.Add("Sec-Fetch-Site", "cross-site");
        foreach (var (path, fields) in InvasionOf(site, zombie.MediaId))
        {
            using var refused = await ana.PostAsync(path, fields);
            refused.StatusCode.Should().Be(HttpStatusCode.Forbidden, "{0} só vale vindo do painel", path);
        }

        // Então nada muda, e a senha de antes ainda entra
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);
        (await site.PlayableAsync()).Should().BeEmpty();
        (await site.PlayerAsync()).Connected.Should().BeTrue();
        await site.Factory.OpenSessionAsync(AdminSite.UserName, site.Password);
    }

    [Fact]
    [Trait("Spec", "SPEC-0040:IT-07")]
    public async Task Campos_de_outro_bar_e_a_virada_no_formulario_sao_ignorados()
    {
        // Dado o Samba, com a virada dele, e a Ana, que é do Rock
        await using var site = await AdminSite.OpenAsync(db);
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        await site.Factory.RunOkAsync("venue", "--slug", "samba", "--night-cutoff", "05:00");
        var rules = await site.Factory.GetRulesAsync(site.Rock.Id);
        var sambaRules = await site.Factory.GetRulesAsync(samba.Id);
        using var ana = await site.EnterAsync();

        // Quando ela salva mandando também o Samba e outra virada
        (await ana.SaveAsync(("nome", "Rock Novo"), ("venueId", samba.Id.Value), ("slug", "samba"), ("virada", "01:00"))).ShouldBeSaved();

        // Então só o nome do Rock muda
        (await site.Factory.FindVenueAsync("rock")).Should().Be(site.Rock with { Name = "Rock Novo" });
        (await site.Factory.GetRulesAsync(site.Rock.Id)).Should().Be(rules);
        (await site.Factory.FindVenueAsync("samba")).Should().Be(samba);
        (await site.Factory.GetRulesAsync(samba.Id)).Should().Be(sambaRules);
    }

    [Theory]
    [InlineData(Hostile)]
    [InlineData("Bar do Zé & Cia")]
    [Trait("Spec", "SPEC-0040:IT-07")]
    public async Task Nome_do_bar_aparece_como_texto_no_cliente_e_no_painel(string name)
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();

        (await ana.SaveAsync(("nome", name))).ShouldBeSaved();

        // O navegador lê o nome exato, sem entidade à mostra e sem marca
        using var phone = site.Phone();
        var entry = (await phone.GetAsync("/b/rock")).ShouldBeOk();
        var panel = (await ana.OpenAsync()).ShouldBeOk();
        var settings = await ana.OpenSettingsAsync();
        entry.Text.Should().Contain(name);
        panel.Text.Should().Contain(name);
        settings.ValueOf("nome").Should().Be(name);
        foreach (var html in new[] { entry.Html, panel.Html, settings.Html })
        {
            html.Contains(Hostile, StringComparison.OrdinalIgnoreCase).Should().BeFalse("o nome é texto");
        }
    }

    // As quatro ações da página, com campos que mudariam alguma coisa.
    private static (string Path, (string, object)[] Fields)[] InvasionOf(AdminSite site, Guid bannedMediaId) =>
    [
        (SettingsSteps.Address, RenamedTo("Bar Invadido")),
        (SettingsSteps.BringBack, [("mediaId", bannedMediaId)]),
        (SettingsSteps.ChangePassword, [("atual", site.Password)]),
        (SettingsSteps.Disconnect, []),
    ];

    // As regras de nascença do Rock, com outro nome.
    private static (string, object)[] RenamedTo(string name) =>
    [
        ("nome", name), ("comandaDe", 1), ("comandaAte", 300), ("porComanda", 3), ("minutosMusica", 10), ("minutosRepetir", 60),
        ("votosTirar", 5), ("buscas", 5),
    ];
}
