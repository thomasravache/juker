using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class SecuritySettingsTests
{
    private const string PublicUrl = "Juker:PublicUrl";
    private const string TrustedProxies = "Juker:TrustedProxies";
    private const string MissingUrl = "Falta a configuração Juker:PublicUrl.";
    private const string InvalidUrl = "A configuração Juker:PublicUrl precisa ser um endereço https:// sem caminho nem barra no fim.";

    [Theory]
    [InlineData("Production", PublicUrl, "", MissingUrl)]
    [InlineData("Production", PublicUrl, "http://juker.test", InvalidUrl)]
    [InlineData("Production", PublicUrl, "https://juker.test/", InvalidUrl)]
    [InlineData("Production", PublicUrl, "https://juker.test/x", InvalidUrl)]
    [InlineData("Production", PublicUrl, "https://juker.test?x=1", InvalidUrl)]
    [InlineData("Production", PublicUrl, "juker.test", InvalidUrl)]
    [InlineData("Staging", PublicUrl, "http://juker.test", InvalidUrl)]
    [InlineData("Production", TrustedProxies, "172.30.0.0/99", "A configuração Juker:TrustedProxies tem uma rede inválida: 172.30.0.0/99.")]
    [InlineData("Production", TrustedProxies, "172.30.0.0/24,nada", "A configuração Juker:TrustedProxies tem uma rede inválida: nada.")]
    [InlineData("Staging", TrustedProxies, "172.30.0.0/99", "A configuração Juker:TrustedProxies tem uma rede inválida: 172.30.0.0/99.")]
    [Trait("Spec", "SPEC-0009:IT-11")]
    public async Task Configuracao_faltando_ou_invalida_nao_deixa_o_host_subir(string environment, string key, string value, string message)
    {
        // Dado o host com uma chave só fora do contrato
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, environment);
        await using var broken = factory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

        // Quando ele sobe
        var start = () =>
        {
            using var client = broken.CreateClient();
        };

        // Então falha dizendo o que corrigir
        start.Should().Throw<Exception>().WithMessage($"*{message}*");
    }

    [Theory]
    [InlineData("Production", "https://juker.test", "172.30.0.0/24,fd00:6a75::/64")]
    [InlineData("Production", "https://juker.test:8443", "")]
    [InlineData("Staging", "", "")]
    [Trait("Spec", "SPEC-0009:IT-11")]
    public async Task Configuracao_certa_deixa_o_host_subir(string environment, string publicUrl, string trustedProxies)
    {
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, environment);
        await using var configured = factory.WithWebHostBuilder(builder => builder
            .UseSetting(PublicUrl, publicUrl)
            .UseSetting(TrustedProxies, trustedProxies));
        using var client = configured.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
