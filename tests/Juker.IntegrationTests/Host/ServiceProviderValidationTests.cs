using System.Net;
using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.IntegrationTests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Host;

[Trait("Category", "Integration")]
public sealed class ServiceProviderValidationTests
{
    [Fact]
    [Trait("Spec", "SPEC-0033:IT-06")]
    public async Task Host_de_desenvolvimento_sobe_mesmo_com_um_servico_cuja_dependencia_ninguem_registrou()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado o host em Development com um serviço que depende de um módulo que falta
        await using var factory = new HostEnvironmentFactory(
            HostSettings.UnusedConnectionString, "Development", services => services.AddScoped<ServiceWithMissingDependency>());

        // Quando ele sobe
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), ct);

        // Então atende
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-06")]
    public async Task Servico_de_requisicao_pedido_na_raiz_e_erro_em_Development()
    {
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, "Development");

        // Dado que dentro de um escopo o bar da requisição é entregue
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantScope>().VenueId.Should().BeNull();

        // Quando ele é pedido na raiz, então é erro
        var fromRoot = () => factory.Services.GetRequiredService<TenantScope>();
        fromRoot.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-06")]
    public async Task Servico_de_requisicao_pedido_na_raiz_e_entregue_em_Production()
    {
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, "Production");

        factory.Services.GetRequiredService<TenantScope>().Should().NotBeNull();
    }
}
