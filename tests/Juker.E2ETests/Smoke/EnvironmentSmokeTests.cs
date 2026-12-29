using System.Net;
using AwesomeAssertions;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Smoke;

/// <summary>
/// Smoke do ambiente (SPEC-0025:CT-01, ADR-0013 regras 1 e 12): com <c>JUKER_E2E_BASE_URL</c>, roda contra o ambiente
/// implantado, sem AppHost e sem a API <c>/_test/*</c>; sem a variável, contra o AppHost no ambiente E2E. Só lê páginas
/// públicas: o pacote fecha <c>/health/ready</c> para quem vem de fora (SPEC-0006).
/// </summary>
[Trait("Category", "Smoke")]
public sealed class EnvironmentSmokeTests(AspireAppFixture app) : IClassFixture<AspireAppFixture>
{
    [Fact]
    [Trait("Spec", "SPEC-0025:CT-01")]
    [Trait("Spec", "SPEC-0006:IT-06")]
    public Task Pagina_inicial_do_ambiente_abre() =>
        ShouldOpenAsync("/", "Uma música de cada comanda por rodada. Ninguém paga para passar na frente.");

    [Fact]
    [Trait("Spec", "SPEC-0025:CT-01")]
    [Trait("Spec", "SPEC-0006:IT-06")]
    public Task Aviso_de_privacidade_do_ambiente_abre() => ShouldOpenAsync("/privacidade", "Aviso de privacidade");

    private async Task ShouldOpenAsync(string path, string text)
    {
        // Dado o endereço do ambiente (AppHost, ou JUKER_E2E_BASE_URL no smoke)
        using var playwright = await Playwright.CreateAsync();
        await using var api = await playwright.APIRequest.NewContextAsync(new() { BaseURL = app.HostUrl.ToString() });

        // Quando a página é aberta
        var response = await api.GetAsync(path, new() { FailOnStatusCode = false });
        await using (response)
        {
            // Então ela responde com o texto dela
            response.Status.Should().Be(200);
            WebUtility.HtmlDecode(await response.TextAsync()).Should().Contain(text);
        }
    }
}
