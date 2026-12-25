using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Juker.Fakes;
using Juker.IntegrationTests.Testing;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary><c>/_test/tv</c> e <c>/_test/requests</c>, que as telas usam para montar os testes E2E.</summary>
[Trait("Category", "Integration")]
public sealed class TestRoutesTests(PostgresFixture db)
{
    private const string TvRoute = "/_test/tv";
    private const string RequestsRoute = "/_test/requests";

    private static readonly VenueInfo Rock = new(new VenueId(Guid.NewGuid()), "rock", "Bar do Rock");

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-08")]
    public async Task Conectam_a_TV_e_pedem_a_musica_do_titulo_inteiro()
    {
        await using var host = await StartAsync("E2E");
        using var client = host.CreateClient();

        // Quando a TV é conectada, então o código devolvido abre a batida
        using var connected = await PostAsync(client, TvRoute, new { slug = "rock" });
        connected.StatusCode.Should().Be(HttpStatusCode.OK);
        using var tv = new TvClient(host.CreateClient().UseSession(AccessPolicies.Tv, await ReadAsync(connected, "token")));
        (await tv.IdleAsync()).Now.Should().BeNull();

        // Quando a comanda 12 pede "Evidências", então a TV toca essa, e não a ao vivo
        using var requested = await RequestAsync(client, "rock", "Evidências");
        requested.StatusCode.Should().Be(HttpStatusCode.OK);
        var now = (await tv.IdleAsync()).Now!;
        (now.Title, now.Comanda, now.RequestId).Should().Be(("Evidências", 12, Guid.Parse(await ReadAsync(requested, "requestId"))));

        // E cada pedido é de um aparelho novo
        using var other = await RequestAsync(client, "rock", "Evidências (Ao Vivo)");
        other.StatusCode.Should().Be(HttpStatusCode.OK);
        var snapshot = await host.Services.GetRequiredService<IQueueModule>().GetAsync(Rock.Id, TestContext.Current.CancellationToken);
        snapshot.Next.Should().ContainSingle().Which.DeviceId.Should().NotBeNull().And.NotBe(snapshot.Now!.DeviceId!.Value);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-08")]
    public async Task Recusam_o_que_nao_da_para_pedir()
    {
        await using var host = await StartAsync("E2E");
        using var client = host.CreateClient();

        await ShouldRefuseAsync("rock", "Sozinho", HttpStatusCode.Conflict, "AMBIGUOUS_TITLE");
        await ShouldRefuseAsync("rock", "Não existe", HttpStatusCode.NotFound, "MEDIA_NOT_FOUND");
        await ShouldRefuseAsync("rock", "Evidência", HttpStatusCode.NotFound, "MEDIA_NOT_FOUND");
        using (var tv = await PostAsync(client, TvRoute, new { slug = "forro" }))
        {
            tv.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        using (var request = await RequestAsync(client, "forro", "Evidências"))
        {
            request.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // Pedido recusado pela fila: o status e o código dela
        var queue = host.Services.GetRequiredService<IQueueModule>();
        await queue.SetAcceptingRequestsAsync(Rock.Id, accepting: false, TestContext.Current.CancellationToken);
        await ShouldRefuseAsync("rock", "Evidências", HttpStatusCode.Forbidden, "REQUESTS_PAUSED");
        (await queue.GetAsync(Rock.Id, TestContext.Current.CancellationToken)).Next.Should().BeEmpty();

        async Task ShouldRefuseAsync(string slug, string title, HttpStatusCode status, string code)
        {
            using var response = await RequestAsync(client, slug, title);
            response.StatusCode.Should().Be(status, "o título é {0}", title);
            (await ReadAsync(response, "code")).Should().Be(code);
        }
    }

    [Theory]
    [InlineData(TvRoute, "{}")]
    [InlineData(TvRoute, """{ "slug": null }""")]
    [InlineData(RequestsRoute, """{ "comanda": 12, "title": "Evidências" }""")]
    [InlineData(RequestsRoute, """{ "slug": null, "comanda": 12, "title": "Evidências" }""")]
    [InlineData(RequestsRoute, """{ "slug": "rock", "comanda": 12 }""")]
    [InlineData(RequestsRoute, """{ "slug": "rock", "comanda": 12, "title": null }""")]
    [Trait("Spec", "SPEC-0020:IT-08")]
    public async Task Sem_o_bar_ou_o_titulo_dao_400(string route, string body)
    {
        await using var host = await StartAsync("E2E");
        using var client = host.CreateClient();

        using var response = await PostAsync(client, route, JsonNode.Parse(body)!);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadAsync(response, "code")).Should().Be("BAD_REQUEST");
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    [Trait("Spec", "SPEC-0020:IT-08")]
    public async Task Fora_do_ambiente_E2E_as_duas_rotas_nao_existem(string environment)
    {
        // Dado que as rotas existem em E2E, com os mesmos dublês; quando o host sobe em outro ambiente, então são 404
        foreach (var (name, expected) in new[] { ("E2E", HttpStatusCode.OK), (environment, HttpStatusCode.NotFound) })
        {
            await using var host = await StartAsync(name);
            using var client = host.CreateClient();
            using var tv = await PostAsync(client, TvRoute, new { slug = "rock" });
            tv.StatusCode.Should().Be(expected, "{0} em {1}", TvRoute, name);
            using var request = await RequestAsync(client, "rock", "Evidências");
            request.StatusCode.Should().Be(expected, "{0} em {1}", RequestsRoute, name);
        }
    }

    private static Task<HttpResponseMessage> RequestAsync(HttpClient client, string slug, string title) =>
        PostAsync(client, RequestsRoute, new { slug, comanda = 12, title });

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body) =>
        client.PostAsJsonAsync(new Uri(path, UriKind.Relative), body, TestContext.Current.CancellationToken);

    private static async Task<string> ReadAsync(HttpResponseMessage response, string field) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty(field).GetString()!;

    private async Task<HostEnvironmentFactory> StartAsync(string environment)
    {
        var host = new HostEnvironmentFactory(
            await db.CreateDatabaseAsync(),
            environment,
            services => services.AddJukerFake<FakeVenues>().AddJukerFake<FakeSessions>().AddJukerFake<FakeCatalog>().AddJukerFake<FakeQueue>());
        ((FakeVenues)host.Services.GetRequiredService<IVenuesModule>()).Add(Rock, new VenueRules { ComandaMin = 1, ComandaMax = 300 });
        var catalog = (FakeCatalog)host.Services.GetRequiredService<ICatalogModule>();
        foreach (var title in new[] { "Evidências (Ao Vivo)", "Evidências", "Sozinho", "Sozinho" })
        {
            var id = Guid.NewGuid();
            catalog.Add(new MediaItem
            {
                MediaId = id,
                Provider = "youtube",
                ExternalId = $"video-{id:N}",
                Title = title,
                Artist = "Artista de Teste",
                Kind = MediaKind.Clip,
                Duration = TimeSpan.FromMinutes(3),
                Playable = true,
            });
        }

        return host;
    }
}
