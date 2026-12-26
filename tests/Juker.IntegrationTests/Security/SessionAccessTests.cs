using System.Net;
using AwesomeAssertions;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class SessionAccessTests(PostgresFixture db)
{
    private const string StaffEntry = "/admin/entrar";
    private const string GuestEntry = "/b/rock";

    [Theory]
    [InlineData(AccessPolicies.Guest, "GET", AccessHost.GuestProbe, GuestEntry)]
    [InlineData(AccessPolicies.Guest, "POST", AccessHost.GuestProbe, GuestEntry)]
    [InlineData(AccessPolicies.Staff, "GET", AccessHost.StaffProbe, StaffEntry)]
    [InlineData(AccessPolicies.Staff, "POST", AccessHost.StaffProbe, StaffEntry)]
    [InlineData(AccessPolicies.Staff, "PUT", "/admin", StaffEntry)]
    [InlineData(AccessPolicies.Tv, "GET", AccessHost.TvProbe, null)]
    [InlineData(AccessPolicies.Tv, "POST", AccessHost.TvProbe, null)]
    [Trait("Spec", "SPEC-0009:IT-01")]
    public async Task Com_sessao_a_rota_responde_com_o_bar_e_sem_sessao_manda_entrar(string policy, string method, string path, string? entry)
    {
        await using var host = new AccessHost(db);

        // Dado a sessão desta política no rock, quando a rota é chamada, então responde com o bar da identidade
        using (var signedIn = host.Client().UseSession(policy, await host.OpenAsync(policy)))
        using (var response = await SendAsync(signedIn, method, path))
        {
            await response.ShouldBeVenueAsync(host.Rock);
        }

        // Quando ela é chamada sem sessão, então manda entrar, sem nenhum dado do bar
        using var anonymous = host.Client();
        using var refused = await SendAsync(anonymous, method, path);
        await refused.ShouldAskToEnterAsync(entry);
    }

    [Theory]
    [InlineData(AccessPolicies.Guest, AccessHost.GuestProbe, GuestEntry)]
    [InlineData(AccessPolicies.Staff, AccessHost.StaffProbe, StaffEntry)]
    [InlineData(AccessPolicies.Tv, AccessHost.TvProbe, null)]
    [Trait("Spec", "SPEC-0009:IT-02")]
    public async Task Sessao_encerrada_para_de_valer_na_requisicao_seguinte(string policy, string path, string? entry)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma sessão que responde
        await using var host = new AccessHost(db);
        var token = await host.OpenAsync(policy);
        using var client = host.Client().UseSession(policy, token);
        using (var before = await SendAsync(client, "GET", path))
        {
            await before.ShouldBeVenueAsync(host.Rock);
        }

        // Quando o módulo dono a encerra (na TV, conectando outra)
        switch (policy)
        {
            case AccessPolicies.Guest:
                await host.Sessions.LeaveAsync(token, cancellationToken);
                break;
            case AccessPolicies.Staff:
                await host.Staff.SignOutAsync(token, cancellationToken);
                break;
            default:
                await host.Playback.ConnectTvAsync(host.Rock.Id, cancellationToken);
                break;
        }

        // Então o mesmo cookie guardado não abre mais nada
        using var after = await SendAsync(client, "GET", path);
        await after.ShouldAskToEnterAsync(entry);
    }

    [Theory]
    [InlineData(AccessPolicies.Guest, AccessHost.GuestProbe, GuestEntry)]
    [InlineData(AccessPolicies.Staff, AccessHost.StaffProbe, StaffEntry)]
    [InlineData(AccessPolicies.Tv, AccessHost.TvProbe, null)]
    [Trait("Spec", "SPEC-0009:IT-02")]
    public async Task Codigo_inventado_vale_como_sem_sessao(string policy, string path, string? entry)
    {
        // Dado uma sessão que responde
        await using var host = new AccessHost(db);
        using var client = host.Client().UseSession(policy, await host.OpenAsync(policy));
        using (var valid = await SendAsync(client, "GET", path))
        {
            await valid.ShouldBeVenueAsync(host.Rock);
        }

        // Quando o cookie passa a levar um código que ninguém emitiu, ou nada
        foreach (var invented in new[] { Guid.NewGuid().ToString("N"), string.Empty })
        {
            client.UseSession(policy, invented);
            using var response = await SendAsync(client, "GET", path);
            await response.ShouldAskToEnterAsync(entry);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-02")]
    public async Task Codigo_do_cliente_no_cookie_da_equipe_nao_abre_o_painel()
    {
        // Dado o código de um cliente
        await using var host = new AccessHost(db);
        var guest = await host.OpenAsync(AccessPolicies.Guest);

        // Quando ele vai nos três cookies
        using var client = host.Client()
            .UseSession(AccessPolicies.Guest, guest)
            .UseSession(AccessPolicies.Staff, guest)
            .UseSession(AccessPolicies.Tv, guest);

        // Então o painel e a TV mandam entrar, e a rota do cliente continua valendo
        using var staff = await SendAsync(client, "GET", AccessHost.StaffProbe);
        await staff.ShouldAskToEnterAsync(StaffEntry);
        using var tv = await SendAsync(client, "GET", AccessHost.TvProbe);
        await tv.ShouldAskToEnterAsync(null);
        using var own = await SendAsync(client, "GET", AccessHost.GuestProbe);
        await own.ShouldBeVenueAsync(host.Rock);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-02")]
    public async Task Sem_o_modulo_dono_registrado_a_rota_manda_entrar()
    {
        // Dado um host em que os três módulos donos ainda não entraram
        await using var host = new AccessHost(db, services =>
        {
            services.RemoveAll<ISessionsModule>();
            services.RemoveAll<IStaffAccounts>();
            services.RemoveAll<IPlaybackModule>();
        }, builder => builder.UseDefaultServiceProvider(options => options.ValidateOnBuild = false));
        var token = Guid.NewGuid().ToString("N");
        using var client = host.Client()
            .UseSession(AccessPolicies.Guest, token)
            .UseSession(AccessPolicies.Staff, token)
            .UseSession(AccessPolicies.Tv, token);

        // Quando as rotas são chamadas com cookie, então respondem como sem sessão
        using var guest = await SendAsync(client, "GET", AccessHost.GuestProbe);
        await guest.ShouldAskToEnterAsync(GuestEntry);
        using var staff = await SendAsync(client, "GET", AccessHost.StaffProbe);
        await staff.ShouldAskToEnterAsync(StaffEntry);
        using var tv = await SendAsync(client, "GET", AccessHost.TvProbe);
        await tv.ShouldAskToEnterAsync(null);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-02")]
    public async Task A_rota_encerra_a_sessao_com_o_codigo_que_vem_na_identidade()
    {
        // Dado uma rota do painel e uma página anônima do cliente que saem como o contrato manda
        await using var host = new AccessHost(db, services => services.AddSingleton<IStartupFilter>(new RoutesFilter(routes =>
        {
            routes.MapPost("/admin/_teste/sair", async (HttpContext http, IStaffAccounts accounts) =>
            {
                await accounts.SignOutAsync(AccessSession.TokenOf(http.User)!, http.RequestAborted);
                return TypedResults.NoContent();
            }).RequireAuthorization(AccessPolicies.Staff);
            routes.MapPost("/b/{slug}/_teste/sair", async (HttpContext http, ISessionsModule sessions) =>
            {
                var entry = await http.AuthenticateAsync(AccessPolicies.Guest);
                await sessions.LeaveAsync(AccessSession.TokenOf(entry.Principal!)!, http.RequestAborted);
                return TypedResults.NoContent();
            }).AllowAnonymous();
        })));
        using var client = host.Client()
            .UseSession(AccessPolicies.Staff, await host.OpenAsync(AccessPolicies.Staff))
            .UseSession(AccessPolicies.Guest, await host.OpenAsync(AccessPolicies.Guest));

        // Quando cada uma sai, então o cookie que sobrou no navegador não vale mais
        (string Exit, string Probe, string Entry)[] exits =
        [
            ("/admin/_teste/sair", AccessHost.StaffProbe, StaffEntry),
            ("/b/rock/_teste/sair", AccessHost.GuestProbe, GuestEntry),
        ];
        foreach (var (exit, probe, entry) in exits)
        {
            using var before = await SendAsync(client, "GET", probe);
            await before.ShouldBeVenueAsync(host.Rock);
            using var left = await SendAsync(client, "POST", exit);
            left.StatusCode.Should().Be(HttpStatusCode.NoContent);
            using var after = await SendAsync(client, "GET", probe);
            await after.ShouldAskToEnterAsync(entry);
        }
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
