using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class RequestOriginTests(PostgresFixture db)
{
    private const string OtherSite = "https://outro.test";
    private const string Connection = "/_prova/conexao";

    [Theory]
    [InlineData("same-origin", null)]
    [InlineData("none", null)]
    [InlineData("same-origin", OtherSite)]
    [InlineData("none", "null")]
    [InlineData(null, AccessHost.Site)]
    [InlineData(null, null)]
    [Trait("Spec", "SPEC-0009:IT-05")]
    public async Task Pedido_do_proprio_site_ou_de_fora_do_navegador_chega_na_rota(string? secFetchSite, string? origin)
    {
        await using var host = HostWithPublicUrl();
        using var client = host.Client()
            .UseSession(AccessPolicies.Staff, await host.OpenAsync(AccessPolicies.Staff))
            .FromSite(secFetchSite, origin);

        using var response = await SendAsync(client, "POST", AccessHost.StaffProbe);

        await response.ShouldBeVenueAsync(host.Rock);
    }

    [Theory]
    [InlineData("cross-site", null)]
    [InlineData("same-site", null)]
    [InlineData("cross-site", AccessHost.Site)]
    [InlineData(null, OtherSite)]
    [InlineData(null, "null")]
    [InlineData(null, "http://juker.test")]
    [InlineData(null, "https://juker.test:8443")]
    [Trait("Spec", "SPEC-0009:IT-05")]
    public async Task Pedido_de_outro_site_e_recusado_com_e_sem_sessao(string? secFetchSite, string? origin)
    {
        // Dado a equipe dentro do painel, em que o mesmo POST do próprio site passa
        await using var host = HostWithPublicUrl();
        using var staff = host.Client().UseSession(AccessPolicies.Staff, await host.OpenAsync(AccessPolicies.Staff));
        using (var own = await SendAsync(staff.FromSite("same-origin", AccessHost.Site), "POST", AccessHost.StaffProbe))
        {
            await own.ShouldBeVenueAsync(host.Rock);
        }

        // Quando ele vem de outro site, então é recusado, e sem cookie a recusa é igual
        using (var refused = await SendAsync(staff.FromSite(secFetchSite, origin), "POST", AccessHost.StaffProbe))
        {
            await refused.ShouldBeBareAsync(HttpStatusCode.Forbidden);
        }

        using var stranger = host.Client().FromSite(secFetchSite, origin);
        using (var refused = await SendAsync(stranger, "POST", AccessHost.StaffProbe))
        {
            await refused.ShouldBeBareAsync(HttpStatusCode.Forbidden);
        }

        // E na área da TV a recusa traz o código e o texto
        using var tv = await SendAsync(stranger, "POST", AccessHost.TvProbe);
        await tv.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "CROSS_SITE", "Não deu para fazer isso a partir de outro site.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-05")]
    public async Task So_metodo_que_le_passa_de_outro_site()
    {
        // Dado uma rota anônima que aceita qualquer método, chamada de outro site
        await using var host = HostWithPublicUrl();
        using var client = host.Client().FromSite("cross-site", OtherSite);

        // Então os que leem passam
        foreach (var method in new[] { "GET", "HEAD", "OPTIONS" })
        {
            using var response = await SendAsync(client, method, Connection);
            response.StatusCode.Should().Be(HttpStatusCode.OK, "{0} não muda nada", method);
        }

        // E os outros não, nem em rota anônima
        foreach (var method in new[] { "POST", "PUT", "PATCH", "DELETE" })
        {
            using var response = await SendAsync(client, method, Connection);
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "{0} pode mudar algo", method);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-05")]
    public async Task Pedido_recusado_nao_chega_na_rota()
    {
        // Dado uma rota que conta quantas vezes rodou
        var runs = 0;
        await using var host = new AccessHost(
            db,
            services => services.AddProbeRoutes(routes => routes.MapPost("/conta", () => TypedResults.Ok(Interlocked.Increment(ref runs)))),
            builder => builder.UseSetting("Juker:PublicUrl", AccessHost.Site));
        using var client = host.Client();

        // Quando outro site e depois o próprio a chamam, então ela só roda para o próprio
        using var refused = await SendAsync(client.FromSite("cross-site", OtherSite), "POST", "/api/_prova/conta");
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        runs.Should().Be(0);
        using var accepted = await SendAsync(client.FromSite("same-origin", AccessHost.Site), "POST", "/api/_prova/conta");
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        runs.Should().Be(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-05")]
    public async Task Sem_a_chave_o_endereco_do_site_e_o_da_requisicao()
    {
        await using var host = new AccessHost(db);
        await ShouldAcceptOnlyAsync(host, accepted: AccessHost.Localhost, refused: AccessHost.Site);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-05")]
    public async Task Com_a_chave_o_endereco_do_site_e_o_dela_e_nao_o_da_requisicao()
    {
        await using var host = HostWithPublicUrl();
        await ShouldAcceptOnlyAsync(host, accepted: AccessHost.Site, refused: AccessHost.Localhost);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-05")]
    public async Task Recusa_reexecutada_para_desenhar_a_pagina_continua_403_e_chega_com_corpo()
    {
        // Dado o host que reexecuta a recusa numa página
        await using var host = new AccessHost(
            db,
            services => services.AddSingleton<IStartupFilter, ReExecuteFilter>(),
            builder => builder.UseSetting("Juker:PublicUrl", AccessHost.Site));
        using var client = host.Client().FromSite("cross-site", OtherSite);

        // Quando um POST de outro site é recusado
        using var response = await SendAsync(client, "POST", AccessHost.StaffProbe);

        // Então a segunda passada não foi recusada: a página foi desenhada, e o status é o da recusa
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("juker.test");
    }

    // POST em http://localhost, com a sessão de Ana e sem o Sec-Fetch-Site.
    private static async Task ShouldAcceptOnlyAsync(AccessHost host, string accepted, string refused)
    {
        using var client = host.Client(AccessHost.Localhost).UseSession(AccessPolicies.Staff, await host.OpenAsync(AccessPolicies.Staff));

        using var passed = await SendAsync(client.FromSite(null, accepted), "POST", AccessHost.StaffProbe);
        await passed.ShouldBeVenueAsync(host.Rock);
        using var blocked = await SendAsync(client.FromSite(null, refused), "POST", AccessHost.StaffProbe);
        await blocked.ShouldBeBareAsync(HttpStatusCode.Forbidden);
    }

    private AccessHost HostWithPublicUrl() =>
        new(db, configureHost: builder => builder.UseSetting("Juker:PublicUrl", AccessHost.Site));

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
