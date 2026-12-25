using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.IntegrationTests.Cli;

/// <summary>
/// Host real sem as chaves <c>Database:MigrateOnStartup</c> e <c>DailyJobs:Enabled</c>, para provar o padrão delas. Quem
/// quer outro valor o passa em <paramref name="settings"/>.
/// </summary>
internal sealed class ModuleHostFactory(
    string connectionString,
    Action<IServiceCollection> configureServices,
    params (string Key, string Value)[] settings) : WebApplicationFactory<Juker.Host.ModuleDescriptor>
{
    // Só contra impasse (uma trava do banco que ninguém solta, por exemplo): a subida leva poucos segundos.
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Sobe o host numa thread própria: o <c>CreateClient</c> prende quem o chama até a subida acabar.</summary>
    public Task<HttpClient> StartAsync(CancellationToken cancellationToken) =>
        Task.Factory.StartNew(CreateClient, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
            .WaitAsync(StartTimeout, cancellationToken);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:juker", connectionString);
        builder.UseSetting("Outbox:DispatcherEnabled", "false");
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(configureServices);
    }
}
