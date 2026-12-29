using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Quem não entrou neste bar e nesta noite não passa. As rotas saem do próprio host: a nova sem proteção também é tentada.</summary>
[Trait("Category", "Integration")]
public sealed partial class AccessTests(PostgresFixture db)
{
    private const string Area = "/b/{slug}";
    private const string SignOut = $"POST {Area}/sair";

    // As da tabela da seção 6, para a varredura não passar por estar vazia.
    private static readonly string[] GuestRoutes =
    [
        $"GET {Area}/buscar", $"POST {Area}/pedidos", $"GET {Area}/fila", $"GET {Area}/fila/trecho", $"POST {Area}/pedidos/{{id}}/remover", SignOut,
    ];

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-10")]
    public async Task Sem_entrada_valida_neste_bar_toda_rota_leva_a_entrar_e_nada_muda()
    {
        // Dado dois bares, a comanda 12 dentro do rock com um pedido, e os endereços que o host conhece
        await using var site = await GuestSite.OpenAsync(db);
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        await site.AddSongsAsync(["Evidências", "Boate Azul"]);
        await site.AddSongsAsync(["Aquarela"], venue: samba);
        using var phone = await site.EnterAsync(12);
        var mine = await site.RequestAsync(12, "Evidências", phone.Device);
        var song = (await site.SongAsync("Boate Azul")).MediaId;
        var routes = RoutesOf(site.Factory.Services);
        routes.Select(route => route.Name).Should().Contain(GuestRoutes);

        // Então só a entrada é aberta
        routes.Where(route => !route.IsForGuestsOnly).Select(route => route.Name).Should().BeEmpty();

        // E as outras, com dados que valem, levam a entrar: sem sessão, com um código inventado e, no outro bar, com a do rock
        using var stranger = site.Phone();
        using var forger = site.Phone();
        forger.SetCookie(GuestPhone.SessionCookie, new string('A', 43));
        forger.SetCookie(GuestPhone.DeviceCookie, $"{phone.Device}");
        var before = await site.ReadQueueAsync();
        foreach (var route in routes)
        {
            (await CallAsync(stranger, route, "rock", mine.RequestId, song)).ShouldGoTo("/b/rock");
            (await CallAsync(forger, route, "rock", mine.RequestId, song)).ShouldGoTo("/b/rock");
            (await CallAsync(phone, route, "samba", mine.RequestId, song)).ShouldGoTo("/b/samba");
            (await site.ReadQueueAsync()).Should().Equal(before, "{0} não pode mudar nada", route.Name);
            (await site.QueueAsync(samba)).Next.Should().BeEmpty();
        }

        // E a sessão continua valendo no rock: as de GET abrem
        (await site.WhoIsAsync(phone.Session))!.Comanda.Should().Be(12);
        foreach (var route in routes.Where(route => route.Method is "GET"))
        {
            ShouldAttend(await CallAsync(phone, route, "rock", mine.RequestId, song), route, routes);
        }

        // E a tela de entrar do outro bar abre como para quem nunca entrou
        (await phone.GetAsync("/b/samba")).ShouldBeOk().Text.Should().Contain("Bar do Samba").And.NotContain(GuestTexts.Ended);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-10")]
    public async Task A_entrada_acaba_as_seis_da_manha()
    {
        // Dado uma sessão da comanda 12 às 05:59
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);
        var mine = await site.RequestAsync(12, "Evidências", phone.Device);
        site.Factory.Time.Advance(new TimeSpan(10, 59, 0));
        var routes = RoutesOf(site.Factory.Services);
        routes.Should().NotBeEmpty();
        foreach (var route in routes.Where(route => route.Method is "GET"))
        {
            ShouldAttend(await CallAsync(phone, route, "rock", mine.RequestId, mine.Media.MediaId), route, routes);
        }

        // Quando dá 06:00
        site.Factory.Time.Advance(TimeSpan.FromMinutes(1));

        // Então toda rota leva a entrar
        foreach (var route in routes)
        {
            (await CallAsync(phone, route, "rock", mine.RequestId, mine.Media.MediaId)).ShouldGoTo("/b/rock");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-10")]
    public async Task Depois_de_Sair_o_cookie_guardado_nao_vale_mais()
    {
        // Dado o cookie de uma sessão que abre a fila
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);
        var mine = await site.RequestAsync(12, "Evidências", phone.Device);
        var kept = phone.Session;
        (await phone.GetAsync("/b/rock/fila")).ShouldBeOk();

        // Quando a pessoa sai
        var left = await phone.SendAsync("/b/rock/sair");

        // Então o cookie da sessão some, o do aparelho fica, e a tela de entrar vem sem o aviso
        left.ShouldGoTo("/b/rock");
        phone.Session.Should().BeNull();
        left.Cookies.Select(cookie => cookie.Name.ToString()).Should().Equal(GuestPhone.SessionCookie);
        (await phone.GetAsync("/b/rock")).ShouldBeOk().Text.Should().NotContain(GuestTexts.Ended);

        // E quem guardou o cookie não entra com ele
        phone.SetCookie(GuestPhone.SessionCookie, kept);
        var before = await site.ReadQueueAsync();
        var routes = RoutesOf(site.Factory.Services);
        routes.Should().NotBeEmpty();
        foreach (var route in routes)
        {
            (await CallAsync(phone, route, "rock", mine.RequestId, mine.Media.MediaId)).ShouldGoTo("/b/rock");
        }

        (await site.ReadQueueAsync()).Should().Equal(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-10")]
    public async Task Depois_de_Recomecar_a_fila_a_tela_diz_que_a_entrada_acabou()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = await site.EnterAsync(12);
        using var stranger = site.Phone();

        await site.ResetEntriesAsync();

        (await phone.GetAsync("/b/rock/fila")).ShouldGoTo("/b/rock");
        var ended = (await phone.GetAsync("/b/rock")).ShouldBeOk();
        ended.Text.Should().Contain(GuestTexts.Ended);
        ended.ValuesOf("comanda").Should().ContainSingle();
        (await stranger.GetAsync("/b/rock")).ShouldBeOk().Text.Should().NotContain(GuestTexts.Ended);

        // E dá para entrar de novo com o código novo
        await site.EnterAsync(phone, 12);
        (await phone.GetAsync("/b/rock")).ShouldGoTo("/b/rock/fila");
    }

    // Todas as rotas de /b/{slug}, menos a própria entrada, que é aberta.
    private static List<GuestRoute> RoutesOf(IServiceProvider services) =>
    [
        .. services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(route => (Route: route, Path: $"/{Constraint().Replace(route.RoutePattern.RawText ?? "", "}").Trim('/')}"))
            .Where(found => found.Path.StartsWith("/b/", StringComparison.OrdinalIgnoreCase) && !string.Equals(found.Path, Area, StringComparison.Ordinal))
            .SelectMany(found => (found.Route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET", "POST"])
                .Select(method => new GuestRoute(method, found.Path, IsForGuestsOnly(found.Route)))),
    ];

    // O {id:guid} do endereço vira {id}, como na tabela da seção 6.
    [GeneratedRegex(":[^}]*}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Constraint();

    // O que sobra no endereço depois do bar: sempre um código.
    [GeneratedRegex("{[^}]*}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Parameter();

    private static bool IsForGuestsOnly(RouteEndpoint route) =>
        route.Metadata.GetMetadata<IAllowAnonymous>() is null
        && route.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => string.Equals(data.Policy, AccessPolicies.Guest, StringComparison.Ordinal));

    // A página de uma busca no YouTube não existe com o código de um pedido: quem está dentro volta para Buscar (SPEC-0014).
    // O endereço de uma ação leva a uma das telas (SPEC-0049).
    private static void ShouldAttend(GuestPage page, GuestRoute route, List<GuestRoute> routes)
    {
        if (route.Path.StartsWith($"{Area}/youtube/", StringComparison.Ordinal))
        {
            page.ShouldGoTo("/b/rock/buscar");
            return;
        }

        if (routes.Contains(route with { Method = "POST" }))
        {
            page.Location.Should().BeOneOf("/b/rock/buscar", "/b/rock/fila");
            return;
        }

        page.ShouldBeOk();
    }

    /// <summary>Chama a rota com todos os campos das telas do cliente, cada um com um valor que muda alguma coisa neste bar.</summary>
    private static Task<GuestPage> CallAsync(GuestPhone phone, GuestRoute route, string slug, Guid request, Guid song)
    {
        var path = Parameter().Replace(route.Path.Replace("{slug}", slug, StringComparison.Ordinal), $"{request}");
        return route.Method is "GET"
            ? phone.GetAsync(path)
            : phone.SendAsync(
                path,
                ("mediaId", song),
                ("q", "evidencias"),
                ("comanda", 12),
                ("ligado", 1),
                ("link", "https://youtu.be/abcDEF123_-"),
                ("deviceId", phone.Cookie(GuestPhone.DeviceCookie) ?? ""));
    }

    private sealed record GuestRoute(string Method, string Path, bool IsForGuestsOnly)
    {
        public string Name => $"{Method} {Path}";
    }
}
