using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Host;

/// <summary>O host confere todos os registros de serviço ao subir, em qualquer ambiente (SPEC-0036).</summary>
[Trait("Category", "Integration")]
public sealed class HostStartupTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    [InlineData("E2E")]
    [InlineData("Production")]
    [Trait("Spec", "SPEC-0036:IT-01")]
    public async Task Host_completo_sobe_e_responde_em_cada_ambiente(string environment)
    {
        // Dado o host real, com a configuração que o ambiente exige
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, environment);

        // Quando ele sobe
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        // Então atende
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    [InlineData("Production")]
    [Trait("Spec", "SPEC-0036:IT-02")]
    public async Task Host_com_registro_faltando_nao_sobe_e_o_erro_cita_o_servico_e_o_que_faltou(string environment)
    {
        // Dado um serviço que pede no construtor uma interface que ninguém registrou
        await using var factory = new HostEnvironmentFactory(
            HostSettings.UnusedConnectionString, environment, services => services.AddScoped<ServiceWithMissingDependency>());

        // Quando o host sobe, então falha antes de atender
        var start = () => factory.CreateClient();

        start.Should().Throw<Exception>().Which.ToString()
            .Should().ContainAll(nameof(ServiceWithMissingDependency), nameof(IUnregisteredDependency));
    }
}
