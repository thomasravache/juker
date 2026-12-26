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
