using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TestModules.Outbox.Plain;
using Xunit;

namespace Juker.IntegrationTests.BuildingBlocks;

[Trait("Category", "Integration")]
public sealed class VenueSeparationTests(PostgresFixture db)
{
    private readonly VenueId _barA = new(Guid.NewGuid());
    private readonly VenueId _barB = new(Guid.NewGuid());

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-02")]
    public async Task Filtro_por_bar_e_filtro_do_modulo_valem_juntos_e_saem_um_de_cada_vez()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado dois itens em cada bar, um deles removido
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddModuleDbContext<PlainTestDbContext>());

        // Quando o escopo usa o bar A, escolhido só depois de o DbContext existir
        await using var scope = factory.Services.CreateAsyncScope();
        var tenant = scope.ServiceProvider.GetRequiredService<TenantScope>();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().Should().BeSameAs(tenant);
        await PlainModule.SeedAsync(factory, ct, (_barA, "A"), (_barB, "B"));
        var items = scope.ServiceProvider.GetRequiredService<PlainTestDbContext>().Items;
        tenant.Use(_barA);

        // Então só vem o item do bar A que vale
        (await items.Select(item => item.Name).ToListAsync(ct)).Should().Equal("A vale");

        // E sem o filtro por bar vêm os que valem dos dois; sem o do módulo, os dois do bar A
        (await items.IgnoreQueryFilters(["Tenant"]).Select(item => item.Name).ToListAsync(ct))
            .Should().BeEquivalentTo("A vale", "B vale");
        (await items.IgnoreQueryFilters(["Removed"]).Select(item => item.Name).ToListAsync(ct))
            .Should().BeEquivalentTo("A vale", "A removido");
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-02")]
    public async Task Consulta_num_escopo_sem_bar_e_erro_em_vez_de_misturar_os_bares()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado itens de dois bares
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddModuleDbContext<PlainTestDbContext>());

        // Quando a consulta roda sem ninguém ter escolhido o bar
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantScope>().VenueId.Should().BeNull();
        await PlainModule.SeedAsync(factory, ct, (_barA, "A"), (_barB, "B"));
        var context = scope.ServiceProvider.GetRequiredService<PlainTestDbContext>();
        var query = async () => await context.Items.ToListAsync(ct);

        // Então não vem item nenhum, só o erro
        await query.Should().ThrowExactlyAsync<TenantNotResolvedException>();
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-03")]
    public async Task Dois_bares_pedidos_ao_mesmo_tempo_veem_cada_um_so_os_seus_itens()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma rota que escolhe o bar do endereço e só consulta depois de a outra requisição escolher o dela
        var bothChose = new Rendezvous(2);
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services
            .AddModuleDbContext<PlainTestDbContext>()
            .AddProbeRoutes(routes => routes.MapGet(
                "/itens/{venue:guid}",
                async (Guid venue, [FromServices] TenantScope tenant, [FromServices] PlainTestDbContext context, CancellationToken aborted) =>
                {
                    tenant.Use(new VenueId(venue));
                    await bothChose.ArriveAsync(aborted);
                    return TypedResults.Ok(await context.Items.Select(item => item.Name).ToListAsync(aborted));
                })));
        using var client = factory.CreateClient();
        await PlainModule.SeedAsync(factory, ct, (_barA, "A"), (_barB, "B"));

        // Quando os dois bares são pedidos ao mesmo tempo
        var responses = await Task.WhenAll(ItemsOfAsync(client, _barA, ct), ItemsOfAsync(client, _barB, ct));

        // Então cada resposta traz só os itens do próprio bar
        responses[0].Should().Equal("A vale");
        responses[1].Should().Equal("B vale");
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-03")]
    public async Task Trocar_de_bar_no_meio_da_requisicao_e_erro_que_nao_mostra_o_id_do_bar()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma rota que escolhe o bar A e depois tenta o bar B
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddProbeRoutes(routes => routes.MapGet(
            "/troca",
            ([FromServices] TenantScope tenant) =>
            {
                tenant.Use(_barA);
                tenant.Use(_barB);
                return TypedResults.Ok();
            })));
        using var client = factory.CreateClient();

        // Quando ela é chamada
        using var response = await client.GetAsync(new Uri("/api/_prova/troca", UriKind.Relative), ct);

        // Então responde o erro comum, sem o id do bar A
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync(ct);
        JsonDocument.Parse(body).RootElement.GetProperty("code").GetString().Should().Be("UNEXPECTED");
        body.Should().NotContain(_barA.Value.ToString());
    }

    private static async Task<string[]?> ItemsOfAsync(HttpClient client, VenueId venue, CancellationToken ct)
    {
        using var response = await client.GetAsync(new Uri($"/api/_prova/itens/{venue.Value}", UriKind.Relative), ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<string[]>(ct);
    }
}
