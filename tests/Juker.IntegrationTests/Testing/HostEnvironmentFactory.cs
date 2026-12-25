using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.IntegrationTests.Testing;

/// <summary>
/// Host real do Juker num ambiente escolhido (<c>Development</c>, <c>E2E</c>, <c>Staging</c>, <c>Production</c>), para o
/// SPEC-0025:IT-02 e a SPEC-0033. Diferente da <c>JukerApiFactory</c>, não troca o <see cref="TimeProvider"/>: o teste
/// observa o que o host registra.
/// </summary>
/// <remarks>
/// O tipo de entrada é um tipo público do <c>Juker.Host</c> (a factory usa só o assembly dele): este projeto também
/// referencia o AppHost, que tem o próprio <c>Program</c>.
/// </remarks>
internal sealed class HostEnvironmentFactory(
    string connectionString,
    string environment,
    Action<IServiceCollection>? configureServices = null,
    string? publicUrl = null,
    bool forwardedHeaders = false) : WebApplicationFactory<Juker.Host.ModuleDescriptor>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseJukerSettings(environment, connectionString);
        if (publicUrl is not null)
        {
            builder.UseSetting("Juker:PublicUrl", publicUrl);
        }

        if (forwardedHeaders)
        {
            // O mesmo que a variável ASPNETCORE_FORWARDEDHEADERS_ENABLED=true.
            builder.UseSetting("ForwardedHeaders_Enabled", "true");
        }

        if (configureServices is not null)
        {
            builder.ConfigureTestServices(configureServices);
        }
    }
}
