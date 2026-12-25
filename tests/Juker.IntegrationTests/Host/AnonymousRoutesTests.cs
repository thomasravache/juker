using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Host;

[Trait("Category", "Integration")]
public sealed class AnonymousRoutesTests
{
    // Cada grupo de rotas e um ambiente em que ele existe.
    [Theory]
    [InlineData("E2E", "/_test")]
    [InlineData("E2E", "/health")]
    [InlineData("Development", "/_diag")]
    [InlineData("Development", "/health")]
    [Trait("Spec", "SPEC-0033:IT-11")]
    public async Task Rotas_de_teste_diagnostico_e_saude_declaram_que_sao_anonimas(string environment, string prefix)
    {
        // Dado as rotas do host no ambiente
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, environment);
        using var client = factory.CreateClient();
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(route => $"/{route.RoutePattern.RawText?.TrimStart('/')}".StartsWith($"{prefix}/", StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Então o grupo tem ao menos uma rota, e todas são anônimas
        routes.Should().NotBeEmpty();
        routes.Should().AllSatisfy(route => route.Metadata.GetMetadata<IAllowAnonymous>()
            .Should().NotBeNull("{0} declara AllowAnonymous", route.RoutePattern.RawText));
    }
}
