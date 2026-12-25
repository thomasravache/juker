using System.Net;
using AwesomeAssertions;
using Juker.Infrastructure.Security;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class RequestLimitsTests(PostgresFixture db)
{
    private const int MaxBody = 65_536;
    private const int PerMinute = 120;

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-09")]
    public async Task Corpo_de_64_KB_passa_e_com_um_byte_a_mais_e_recusado()
    {
        await using var host = new AccessHost(db);
        using var tv = host.Client().UseSession(AccessPolicies.Tv, await host.OpenAsync(AccessPolicies.Tv));

        // Quando a TV manda 65.536 bytes, então passa; com um a mais, é recusada
        using (var accepted = await PostAsync(tv, AccessHost.TvProbe, MaxBody))
        {
            await accepted.ShouldBeVenueAsync(host.Rock);
        }

        using (var refused = await PostAsync(tv, AccessHost.TvProbe, MaxBody + 1))
        {
            await refused.ShouldBeProblemAsync(HttpStatusCode.RequestEntityTooLarge, "BODY_TOO_LARGE", "Esse envio é grande demais.");
        }

        // E fora de /api a recusa é só o status, antes de olhar a sessão
        using var anonymous = host.Client();
        using var page = await PostAsync(anonymous, AccessHost.StaffProbe, MaxBody + 1);
        await page.ShouldBeBareAsync(HttpStatusCode.RequestEntityTooLarge);

        // E o Kestrel tem o mesmo limite, para corpo sem tamanho declarado
        host.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value.Limits.MaxRequestBodySize.Should().Be(MaxBody);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-09")]
    public async Task Corpo_grande_demais_nao_chega_na_rota()
    {
        // Dado uma rota que conta quantas vezes rodou
        var runs = 0;
        await using var host = new AccessHost(
            db,
            services => services.AddProbeRoutes(routes => routes.MapPost("/conta", () => TypedResults.Ok(Interlocked.Increment(ref runs)))));
        using var client = host.Client();

        using var refused = await PostAsync(client, "/api/_prova/conta", MaxBody + 1);
        refused.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        runs.Should().Be(0);
        using var accepted = await PostAsync(client, "/api/_prova/conta", MaxBody);
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        runs.Should().Be(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-09")]
    public async Task Recusa_por_tamanho_reexecutada_continua_413_e_chega_com_corpo()
    {
        await using var host = new AccessHost(db, services => services.AddSingleton<IStartupFilter, ReExecuteFilter>());
        using var client = host.Client();

        using var response = await PostAsync(client, AccessHost.StaffProbe, MaxBody + 1);

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("juker.test");
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-10")]
    public async Task A_121a_requisicao_da_sessao_no_minuto_e_recusada_e_as_outras_sessoes_seguem()
    {
        // Dado duas sessões no rock e o relógio parado
        await using var host = new AccessHost(db);
        using var first = host.Client().UseSession(AccessPolicies.Guest, host.OpenGuest(12));
        using var second = host.Client().UseSession(AccessPolicies.Guest, host.OpenGuest(13));

        // Quando a primeira abre a página 121 vezes, então 120 passam e a última não
        for (var i = 1; i <= PerMinute; i++)
        {
            using var response = await GetAsync(first, AccessHost.GuestProbe);
            response.StatusCode.Should().Be(HttpStatusCode.OK, "a requisição {0} está no limite", i);
        }

        using (var refused = await GetAsync(first, AccessHost.GuestProbe))
        {
            await refused.ShouldBeBareAsync(HttpStatusCode.TooManyRequests);
        }

        // E a segunda sessão segue
        using (var other = await GetAsync(second, AccessHost.GuestProbe))
        {
            await other.ShouldBeVenueAsync(host.Rock);
        }

        // E a primeira só volta quando completa 1 minuto
        host.Time.Advance(TimeSpan.FromSeconds(59));
        using (var early = await GetAsync(first, AccessHost.GuestProbe))
        {
            await early.ShouldBeBareAsync(HttpStatusCode.TooManyRequests);
        }

        host.Time.Advance(TimeSpan.FromSeconds(1));
        using var back = await GetAsync(first, AccessHost.GuestProbe);
        await back.ShouldBeVenueAsync(host.Rock);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-10")]
    public async Task Em_api_a_recusa_por_ritmo_traz_o_codigo_e_o_texto()
    {
        // Dado uma rota Guest em /api, que o produto ainda não tem
        await using var host = new AccessHost(db, services => services.AddSingleton<IStartupFilter>(new RoutesFilter(routes =>
            routes.MapGet("/api/_teste/cliente", () => TypedResults.NoContent()).RequireAuthorization(AccessPolicies.Guest))));
        using var client = host.Client().UseSession(AccessPolicies.Guest, host.OpenGuest());
        for (var i = 1; i <= PerMinute; i++)
        {
            using var response = await GetAsync(client, "/api/_teste/cliente");
            response.StatusCode.Should().Be(HttpStatusCode.NoContent, "a requisição {0} está no limite", i);
        }

        using var refused = await GetAsync(client, "/api/_teste/cliente");

        await refused.ShouldBeProblemAsync(
            HttpStatusCode.TooManyRequests, "RATE_LIMITED", "Muitos toques em pouco tempo. Espere um minuto e tente de novo.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-10")]
    public async Task O_limitador_e_um_so_para_o_host_e_segue_o_relogio_dele()
    {
        await using var host = new AccessHost(db);
        var once = new AttemptRule("teste-do-host", 1, TimeSpan.FromMinutes(1));

        // Dado uma reserva feita numa requisição
        await using (var scope = host.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<IAttemptLimiter>().TryReserve(once, "A").Should().BeTrue();
        }

        // Então ela vale em outra, até o relógio do host passar da janela
        await using var other = host.Services.CreateAsyncScope();
        var limiter = other.ServiceProvider.GetRequiredService<IAttemptLimiter>();
        limiter.TryReserve(once, "A").Should().BeFalse();
        host.Time.Advance(TimeSpan.FromMinutes(1));
        limiter.TryReserve(once, "A").Should().BeTrue();
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, int size)
    {
        using var content = new ByteArrayContent(new byte[size]);
        return await client.PostAsync(new Uri(path, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path) =>
        client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
}
