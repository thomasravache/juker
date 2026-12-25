using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class RouteDeclarationTests(PostgresFixture db)
{
    // A lista fechada da SPEC-0009 (seção 6). Rota anônima nova só entra aqui por emenda.
    private static readonly string[] AnonymousRoutes =
        ["/b/{slug}", "/tv", "/tv/entrar", "/admin/entrar", "/", "/privacidade", "/erro"];

    private static readonly string[] AnonymousAreas = ["/health/", "/_diag/", "/_test/"];

    [Theory]
    [InlineData("Testing")]
    [InlineData("E2E")]
    [Trait("Spec", "SPEC-0009:IT-04")]
    public async Task Toda_rota_do_host_declara_a_politica_do_endereco_dela_ou_esta_na_lista_de_anonimas(string environment)
    {
        // Dado o host sem as rotas de prova, que conhece as três políticas e nega o que não declara nenhuma
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, environment);
        var policies = factory.Services.GetService<IAuthorizationPolicyProvider>();
        policies.Should().NotBeNull("o host tem autorização");
        (await policies.GetFallbackPolicyAsync()).Should().NotBeNull("rota sem declaração é negada");
        foreach (var policy in new[] { AccessPolicies.Guest, AccessPolicies.Staff, AccessPolicies.Tv })
        {
            (await policies.GetPolicyAsync(policy)).Should().NotBeNull("a política {0} existe", policy);
        }

        // Então nenhuma rota dele foge da tabela
        var routes = RoutesOf(factory.Services);
        routes.Should().NotBeEmpty();
        routes.Select(Violation).OfType<string>().Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-04")]
    public async Task Rota_sem_declaracao_responde_401_ate_para_quem_tem_sessao_e_a_varredura_a_encontra()
    {
        // Dado o host com as rotas de prova, entre elas as que fogem da tabela de propósito
        await using var host = new AccessHost(db);

        // Então a varredura acusa as que não têm declaração e as anônimas fora da lista, e só elas
        RoutesOf(host.Services).Select(Violation).OfType<string>().Should().BeEquivalentTo(
            "/_prova/sem-declaracao: sem política nem AllowAnonymous",
            "/_prova/conexao: anônima fora da lista",
            "/_prova/entrar: anônima fora da lista",
            "/_prova/sair: anônima fora da lista",
            "/b/{slug}/_prova/entrou: anônima fora da lista");

        // E a sem declaração não abre sem sessão nem com nenhuma das três
        using (var anonymous = host.Client())
        using (var response = await SendAsync(anonymous, "GET", "/_prova/sem-declaracao"))
        {
            await response.ShouldBeBareAsync(HttpStatusCode.Unauthorized);
        }

        foreach (var policy in new[] { AccessPolicies.Guest, AccessPolicies.Staff, AccessPolicies.Tv })
        {
            using var client = host.Client().UseSession(policy, await host.OpenAsync(policy));
            using var response = await SendAsync(client, "GET", "/_prova/sem-declaracao");
            await response.ShouldBeBareAsync(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-04")]
    public async Task Endereco_que_nao_existe_da_404_e_metodo_que_a_rota_nao_aceita_da_405()
    {
        // Dado que a rota existe e, sem sessão, manda entrar
        await using var host = new AccessHost(db);
        using var client = host.Client();
        using (var existing = await SendAsync(client, "GET", AccessHost.StaffProbe))
        {
            await existing.ShouldAskToEnterAsync("/admin/entrar");
        }

        // Então negar por padrão não esconde o 404 nem o 405
        using var page = await SendAsync(client, "GET", "/nada");
        page.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var api = await SendAsync(client, "GET", "/api/nada");
        api.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var method = await SendAsync(client, "DELETE", AccessHost.StaffProbe);
        method.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    private static List<RouteEndpoint> RoutesOf(IServiceProvider services) =>
        [.. services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()];

    // O que há de errado com a rota, ou nulo se ela segue a tabela da seção 6.
    private static string? Violation(RouteEndpoint route)
    {
        var address = $"/{route.RoutePattern.RawText?.Trim('/')}";
        if (route.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return IsAnonymousByContract(address, route) ? null : $"{address}: anônima fora da lista";
        }

        var declared = route.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy).ToList();
        if (declared.Count == 0)
        {
            return $"{address}: sem política nem AllowAnonymous";
        }

        var expected = PolicyOf(address);
        return declared.TrueForAll(policy => expected is not null && string.Equals(policy, expected, StringComparison.Ordinal))
            ? null
            : $"{address}: política {string.Join(", ", declared)}, e não {expected ?? "nenhuma"}";
    }

    private static bool IsAnonymousByContract(string address, RouteEndpoint route) =>
        AnonymousRoutes.Contains(address, StringComparer.Ordinal)
        || AnonymousAreas.Any(area => address.StartsWith(area, StringComparison.Ordinal))
        || route.Metadata.GetMetadata<StaticAssetDescriptor>() is not null;

    private static string? PolicyOf(string address) => address switch
    {
        "/admin" => AccessPolicies.Staff,
        _ when address.StartsWith("/admin/", StringComparison.Ordinal) => AccessPolicies.Staff,
        _ when address.StartsWith("/b/{slug}/", StringComparison.Ordinal) => AccessPolicies.Guest,
        _ when address.StartsWith("/api/v1/tv/", StringComparison.Ordinal) => AccessPolicies.Tv,
        _ => null,
    };

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
