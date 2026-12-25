using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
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
public sealed class VenueIsolationTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0009:IT-03")]
    public async Task Sessao_do_rock_so_abre_o_rock()
    {
        // Dado uma sessão de cliente no rock
        await using var host = new AccessHost(db);
        using var client = host.Client().UseSession(AccessPolicies.Guest, host.OpenGuest());

        // Quando ela é usada no endereço de outro bar, ou de um que não existe, então manda entrar naquele endereço
        foreach (var slug in new[] { "samba", "nao-existe" })
        {
            using var response = await GetAsync(client, $"/b/{slug}/_prova");
            await response.ShouldAskToEnterAsync($"/b/{slug}");
        }

        // E no rock ela continua valendo
        using var own = await GetAsync(client, AccessHost.GuestProbe);
        await own.ShouldBeVenueAsync(host.Rock);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-03")]
    public async Task Pagina_anonima_le_a_entrada_do_proprio_bar()
    {
        // Dado uma sessão de cliente no rock
        await using var host = new AccessHost(db);
        var token = host.OpenGuest();
        using var client = host.Client().UseSession(AccessPolicies.Guest, token);

        // Então a página do rock sabe quem entrou, e para a de outro bar ou de um que não existe é como sem cookie
        (await ReadEntryAsync(client, "rock")).Should().Be((host.Rock.Id.Value, "succeeded"));
        (await ReadEntryAsync(client, "samba")).Should().Be((null, "none"));
        (await ReadEntryAsync(client, "nao-existe")).Should().Be((null, "none"));
        using var stranger = host.Client();
        (await ReadEntryAsync(stranger, "rock")).Should().Be((null, "none"));

        // Quando a sessão é encerrada, então a página sabe que a entrada acabou
        await host.Sessions.LeaveAsync(token, TestContext.Current.CancellationToken);
        (await ReadEntryAsync(client, "rock")).Should().Be((null, "failure"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-03")]
    public async Task Codigo_inventado_ou_vencido_e_falha_na_pagina_anonima()
    {
        await using var host = new AccessHost(db);

        // Dado um código que ninguém emitiu
        using var client = host.Client().UseSession(AccessPolicies.Guest, Guid.NewGuid().ToString("N"));
        (await ReadEntryAsync(client, "rock")).Should().Be((null, "failure"));

        // E um que valia até a virada da noite, às 09:00 UTC do dia seguinte
        client.UseSession(AccessPolicies.Guest, host.OpenGuest());
        (await ReadEntryAsync(client, "rock")).Should().Be((host.Rock.Id.Value, "succeeded"));
        host.Time.SetUtcNow(new DateTimeOffset(2030, 1, 2, 9, 0, 0, TimeSpan.Zero));
        (await ReadEntryAsync(client, "rock")).Should().Be((null, "failure"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-03")]
    public async Task Em_pagina_anonima_o_usuario_fica_vazio_mesmo_com_os_tres_cookies()
    {
        // Dado uma página anônima que olha só o http.User, e a mesma leitura numa rota com política
        await using var host = new AccessHost(db, services => services.AddSingleton<IStartupFilter>(new RoutesFilter(routes =>
        {
            routes.MapGet("/b/{slug}/_teste/anonima", (HttpContext http) => TypedResults.Ok(AccessSession.TokenOf(http.User) is not null))
                .AllowAnonymous();
            routes.MapGet("/b/{slug}/_teste/politica", (HttpContext http) => TypedResults.Ok(AccessSession.TokenOf(http.User) is not null))
                .RequireAuthorization(AccessPolicies.Guest);
        })));
        using var client = host.Client();
        foreach (var policy in new[] { AccessPolicies.Guest, AccessPolicies.Staff, AccessPolicies.Tv })
        {
            client.UseSession(policy, await host.OpenAsync(policy));
        }

        // Então só a rota com política tem alguém no http.User
        var cancellationToken = TestContext.Current.CancellationToken;
        (await client.GetFromJsonAsync<bool>(new Uri("/b/rock/_teste/politica", UriKind.Relative), cancellationToken)).Should().BeTrue();
        (await client.GetFromJsonAsync<bool>(new Uri("/b/rock/_teste/anonima", UriKind.Relative), cancellationToken)).Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-03")]
    public async Task Slug_com_acento_vai_codificado_no_Location()
    {
        // Dado o endereço /b/jo%C3%A3o/_prova, que o servidor entrega decodificado, sem sessão
        await using var host = new AccessHost(db);

        // Quando a rota manda entrar; lido no HttpContext, porque o HttpClient codificaria o texto sozinho
        var context = await host.SendAsync(http => http.Request.Path = PathString.FromUriComponent("/b/jo%C3%A3o/_prova"));

        // Então o texto do Location é o endereço codificado, que o Kestrel aceita
        context.Response.StatusCode.Should().Be(StatusCodes.Status303SeeOther);
        context.Response.Headers.Location.ToString().Should().Be("/b/jo%C3%A3o");
    }

    private static async Task<(Guid? Venue, string? Result)> ReadEntryAsync(HttpClient client, string slug)
    {
        using var response = await GetAsync(client, $"/b/{slug}/_prova/entrou");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var entry = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var venue = entry.GetProperty("venue");
        return (venue.ValueKind == JsonValueKind.Null ? null : venue.GetGuid(), entry.GetProperty("result").GetString());
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path) =>
        client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
}
