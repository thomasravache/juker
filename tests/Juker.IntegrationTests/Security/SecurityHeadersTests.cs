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
public sealed class SecurityHeadersTests(PostgresFixture db)
{
    private const string Csp = "default-src 'self'; img-src 'self' https://i.ytimg.com; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";
    private const string TvCsp = Csp + "; script-src 'self' https://www.youtube.com https://s.ytimg.com; frame-src https://www.youtube.com";
    private const string Permissions = "camera=(), microphone=(), geolocation=()";
    private const string TvPermissions = Permissions + ", autoplay=(self \"https://www.youtube.com\")";
    private const string TransportSecurity = "Strict-Transport-Security";
    private const int TooLarge = 65_537;

    [Theory]
    [InlineData("GET", AccessHost.StaffProbe, true, null, 0, HttpStatusCode.OK)]
    [InlineData("GET", "/health/live", false, null, 0, HttpStatusCode.OK)]
    [InlineData("GET", AccessHost.StaffProbe, false, null, 0, HttpStatusCode.SeeOther)]
    [InlineData("GET", AccessHost.TvProbe, false, null, 0, HttpStatusCode.Unauthorized)]
    [InlineData("POST", AccessHost.StaffProbe, true, "cross-site", 0, HttpStatusCode.Forbidden)]
    [InlineData("POST", AccessHost.TvProbe, false, "cross-site", 0, HttpStatusCode.Forbidden)]
    [InlineData("GET", "/nada", false, null, 0, HttpStatusCode.NotFound)]
    [InlineData("GET", "/tvx", false, null, 0, HttpStatusCode.NotFound)]
    [InlineData("POST", AccessHost.StaffProbe, true, null, TooLarge, HttpStatusCode.RequestEntityTooLarge)]
    [InlineData("GET", "/api/_prova/falha", false, null, 0, HttpStatusCode.InternalServerError)]
    [Trait("Spec", "SPEC-0009:IT-07")]
    public async Task Toda_resposta_traz_os_cabecalhos_comuns(
        string method, string path, bool signedIn, string? site, int bodySize, HttpStatusCode status)
    {
        await using var host = new AccessHost(db, AddFailure);
        using var client = host.Client().FromSite(site, origin: null);
        if (signedIn)
        {
            client.UseSession(AccessPolicies.Staff, await host.OpenAsync(AccessPolicies.Staff));
        }

        using var response = await SendAsync(client, method, path, bodySize);

        response.StatusCode.Should().Be(status);
        ShouldHaveTheHeaders(response, Csp, Permissions);
    }

    [Theory]
    [InlineData("GET", "/tv", null, 0, HttpStatusCode.OK)]
    [InlineData("GET", "/tv/entrar", null, 0, HttpStatusCode.OK)]
    [InlineData("GET", "/tv/nada", null, 0, HttpStatusCode.NotFound)]
    [InlineData("POST", "/tv/entrar", "cross-site", 0, HttpStatusCode.Forbidden)]
    [InlineData("POST", "/tv/entrar", null, TooLarge, HttpStatusCode.RequestEntityTooLarge)]
    [Trait("Spec", "SPEC-0009:IT-07")]
    public async Task As_paginas_da_TV_liberam_o_YouTube_seja_qual_for_o_status(
        string method, string path, string? site, int bodySize, HttpStatusCode status)
    {
        // Dado as duas páginas da TV, que a SPEC-0007 e a SPEC-0021 vão criar de verdade
        await using var host = new AccessHost(db, services => services.AddSingleton<IStartupFilter>(new RoutesFilter(routes =>
        {
            routes.MapGet("/tv", () => TypedResults.Ok()).AllowAnonymous().WithOrder(-1);
            routes.MapMethods("/tv/entrar", [HttpMethods.Get, HttpMethods.Post], () => TypedResults.Ok()).AllowAnonymous().WithOrder(-1);
        })));
        using var client = host.Client().FromSite(site, origin: null);

        using var response = await SendAsync(client, method, path, bodySize);

        response.StatusCode.Should().Be(status);
        ShouldHaveTheHeaders(response, TvCsp, TvPermissions);
    }

    [Theory]
    [InlineData("POST", AccessHost.StaffProbe, "cross-site", HttpStatusCode.Forbidden, Csp, Permissions)]
    [InlineData("GET", "/tv/nada", null, HttpStatusCode.NotFound, TvCsp, TvPermissions)]
    [Trait("Spec", "SPEC-0009:IT-07")]
    public async Task Na_resposta_reexecutada_vale_o_endereco_pedido(
        string method, string path, string? site, HttpStatusCode status, string csp, string permissions)
    {
        // Dado o host que reexecuta a recusa numa página de endereço comum
        await using var host = new AccessHost(db, services => services.AddSingleton<IStartupFilter, ReExecuteFilter>());
        using var client = host.Client().FromSite(site, origin: null);

        using var response = await SendAsync(client, method, path, bodySize: 0);

        // Então a página foi desenhada, e os cabeçalhos, uma vez só, são os do endereço que a pessoa pediu
        response.StatusCode.Should().Be(status);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("juker.test");
        ShouldHaveTheHeaders(response, csp, permissions);
    }

    [Theory]
    [InlineData("Testing", AccessHost.Site, true)]
    [InlineData("Testing", AccessHost.Localhost, false)]
    [InlineData("Testing", "https://localhost", false)]
    [InlineData("Development", AccessHost.Site, false)]
    [Trait("Spec", "SPEC-0009:IT-07")]
    public async Task Strict_Transport_Security_so_sai_em_HTTPS_fora_de_desenvolvimento(string environment, string address, bool expected)
    {
        await using var host = new AccessHost(db, configureHost: builder => builder.UseEnvironment(environment));
        using var client = host.Client(address);

        using var response = await SendAsync(client, "GET", "/health/live", bodySize: 0);

        // Os outros cabeçalhos saem em qualquer endereço e ambiente
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ValuesOf(response, "Content-Security-Policy").Should().Equal(Csp);
        ValuesOf(response, TransportSecurity).Should().Equal(expected ? ["max-age=2592000"] : []);
    }

    private static void ShouldHaveTheHeaders(HttpResponseMessage response, string csp, string permissions)
    {
        ValuesOf(response, "Content-Security-Policy").Should().Equal(csp);
        ValuesOf(response, "Permissions-Policy").Should().Equal(permissions);
        ValuesOf(response, "X-Content-Type-Options").Should().Equal("nosniff");
        ValuesOf(response, "Referrer-Policy").Should().Equal("strict-origin-when-cross-origin");
        ValuesOf(response, TransportSecurity).Should().Equal("max-age=2592000");
    }

    private static string[] ValuesOf(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? [.. values] : [];

    private static void AddFailure(IServiceCollection services) =>
        services.AddProbeRoutes(routes => routes.MapGet("/falha", IResult () => throw new InvalidOperationException("falha de teste")));

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path, int bodySize)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        if (bodySize > 0)
        {
            request.Content = new ByteArrayContent(new byte[bodySize]);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
