using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Playback;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Tv;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Sem o aceite dos termos, o painel inteiro fica fechado, e o bar continua (SPEC-0047, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class TermsGateTests(PostgresFixture db)
{
    private const string Terms = "/admin/termos";
    private const string SignOut = "/admin/sair";
    private const string SignIn = "/admin/entrar";

    // As que a varredura tem de achar, para não passar por estar vazia.
    private static readonly string[] KnownRoutes =
    [
        "GET /admin", "GET /admin/trecho", "GET /admin/noite", "GET /admin/ajustes", "POST /admin/pular", "POST /admin/recomecar",
        "POST /admin/fila/{id}/remover", "POST /admin/ajustes", "POST /admin/ajustes/senha", "POST /admin/ajustes/tv/desconectar",
    ];

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-01")]
    public async Task Sem_aceite_toda_rota_do_painel_leva_aos_termos_sem_executar_nada_e_depois_dele_pular_pula()
    {
        // Dado o bar novo, com uma música tocando, uma esperando, uma vetada e a TV ligada
        await using var site = await AdminSite.OpenAsync(db, acceptTerms: false);
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Zombie"]);
        var banned = await site.SongAsync("Zombie");
        await site.Factory.SetBannedAsync(site.Rock, banned.MediaId, banned: true);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var waiting = await site.RequestAsync(7, "Boate Azul");
        using var ana = await site.EnterAsync();

        // Quando a Ana chama cada rota da equipe que o host tem, com dados que valem
        var routes = AdminRoute.AllOf(site.Factory.Services)
            .Where(route => route.IsForStaffOnly && route.Path is not Terms and not SignOut).ToList();
        routes.Select(route => route.Name).Should().Contain(KnownRoutes);
        var before = await ReadAsync(site);
        foreach (var route in routes)
        {
            using var response = await CallAsync(ana, route, site.Password, playing, waiting, banned.MediaId);

            // Então ela só leva aos termos
            response.StatusCode.Should().Be(HttpStatusCode.SeeOther, "{0} espera o aceite", route.Name);
            response.Headers.Location?.OriginalString.Should().Be(Terms, "{0} espera o aceite", route.Name);
            (await ReadAsync(site)).Should().Equal(before, "{0} não pode mudar nada", route.Name);
        }

        await site.Factory.OpenSessionAsync(AdminSite.UserName, site.Password);

        // E, depois do aceite, a mesma chamada pula a música
        (await ana.SendAsync(Terms, ("versao", 1), ("aceito", 1))).ShouldGoTo("/admin");
        (await ana.SendAsync("/admin/pular", ("requestId", playing.RequestId))).ShouldGoTo("/admin");
        await site.ShouldPlayAsync("Boate Azul");
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-01")]
    public async Task Sem_aceite_a_TV_o_cliente_e_entrar_e_sair_funcionam()
    {
        // Dado o bar novo, com uma música tocando na TV
        await using var site = await AdminSite.OpenAsync(db, acceptTerms: false);
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        var playing = await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        (await tv.IdleAsync()).Now!.RequestId.Should().Be(playing.RequestId);
        using var ana = await site.EnterAsync();
        (await ana.OpenAsync()).ShouldGoTo(Terms);

        // Então um cliente entra e pede, e a TV continua batendo
        using var phone = site.Phone();
        (await phone.SendAsync("/b/rock", ("comanda", 9), ("codigo", (await site.PinAsync()).Code))).ShouldGoTo("/b/rock/buscar");
        var song = await site.SongAsync("Boate Azul");
        (await phone.SendAsync("/b/rock/pedidos", ("mediaId", song.MediaId))).Status.Should().Be(HttpStatusCode.SeeOther);
        await site.ShouldPlayAsync("Evidências", "Boate Azul");
        (await tv.PlayAsync(playing.RequestId, seconds: 2)).Now!.RequestId.Should().Be(playing.RequestId);

        // E outra TV se conecta com o usuário da Ana, e bate
        using var connected = await site.Browser().Http.EnterAsync(AdminSite.UserName, site.Password);
        var token = connected.SetCookies().Should().ContainSingle(cookie => cookie.Name.Value!.Contains("juker-tv", StringComparison.Ordinal)).Subject;
        using var other = new TvClient(site.Browser().Http.UseSession(AccessPolicies.Tv, token.Value.ToString()));
        (await other.IdleAsync()).Now!.RequestId.Should().Be(playing.RequestId);

        // E entrar e sair do painel não esperam o aceite
        using var browser = site.Browser();
        (await browser.GetAsync(SignIn)).ShouldBeOk();
        (await browser.SendAsync(SignIn, ("usuario", AdminSite.UserName), ("senha", site.Password))).ShouldGoTo("/admin");
        (await ana.GetAsync(SignIn)).ShouldGoTo("/admin");
        (await ana.SendAsync(SignOut)).ShouldGoTo(SignIn);
        (await ana.GetAsync(Terms)).ShouldGoTo(SignIn);
        (await site.Factory.GetTermsAsync(site.Rock.Id)).Accepted.Should().BeFalse();
    }

    /// <summary>Tudo o que uma rota do painel muda neste bar.</summary>
    private static async Task<IReadOnlyList<string>> ReadAsync(AdminSite site) =>
    [
        .. await site.ReadStateAsync(site.Rock),
        $"ajustes: {await site.Factory.ReadSettingsAsync("rock")}",
        $"TV conectada: {(await site.PlayerAsync()).Connected}",
        $"aceita do YouTube: {await site.Factory.IsExternalEnabledAsync(site.Rock)}",
    ];

    /// <summary>Chama a rota com todos os campos do painel, cada um com um valor que muda alguma coisa neste bar.</summary>
    private static async Task<HttpResponseMessage> CallAsync(
        PanelClient browser, AdminRoute route, string password, QueueItem playing, QueueItem waiting, Guid banned)
    {
        var path = route.Path.Replace("{id}", $"{waiting.RequestId}", StringComparison.Ordinal);
        if (string.Equals(route.Method, "GET", StringComparison.Ordinal))
        {
            return await browser.Http.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        }

        var bringsBack = path is "/admin/vetar/desfazer" or SettingsSteps.BringBack;
        return await browser.PostAsync(
            path,
            ("requestId", playing.RequestId),
            ("mediaId", bringsBack ? banned : waiting.Media.MediaId),
            ("comanda", 12),
            ("aceitar", 0),
            ("atual", password),
            ("nome", "Bar Trocado"),
            ("comandaDe", 1),
            ("comandaAte", 300),
            ("porComanda", 2),
            ("minutosMusica", 10),
            ("minutosRepetir", 60),
            ("votosTirar", 5),
            ("buscas", 5));
    }
}
