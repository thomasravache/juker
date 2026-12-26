using System.Globalization;
using Juker.Infrastructure.Cli;
using Juker.Infrastructure.Jobs;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace Juker.TestKit;

/// <summary>
/// Host real do Juker para IT (ADR-0012): banco da classe, <see cref="FakeTimeProvider"/> no lugar do
/// <see cref="TimeProvider"/>, <c>Outbox:DispatcherEnabled=false</c> e os esquemas de auth reais.
/// </summary>
public sealed class JukerApiFactory(PostgresFixture db) : WebApplicationFactory<Program>
{
    // Nomes do host (SPEC-0002): connection string do AppHost e ambiente com as rotas de diagnóstico.
    private const string ConnectionStringKey = "ConnectionStrings:juker";
    private const string TestingEnvironment = "Testing";

    // Outbox (ADR-0006/ADR-0012, regra 6): nos IT o dispatcher fica desligado; o DrainOutboxAsync vem na SPEC-0004.
    private const string OutboxDispatcherKey = "Outbox:DispatcherEnabled";

    // O banco da factory já nasce migrado (SPEC-0034).
    private const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    // Nos IT as tarefas diárias só rodam pelo RunDailyJobsAsync (SPEC-0034).
    private const string DailyJobsKey = "DailyJobs:Enabled";

    // Instante fixo e conhecido: o teste avança o relógio explicitamente (ADR-0012, regra 7). Fica à frente do relógio
    // da máquina, que o cliente HTTP usa para jogar fora cookie vencido (SPEC-0031).
    private static readonly DateTimeOffset Epoch = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _db = db;
    private readonly List<Action<IServiceCollection>> _serviceChanges = [];
    private readonly List<(string Key, string Value)> _settings = [];

    // Mais de um quando o teste sobe outro host com o WithWebHostBuilder.
    private readonly List<string> _databases = [];
    private bool _hostConfigured;

    /// <summary>Relógio controlado pelo teste; substitui o <see cref="TimeProvider"/> do host.</summary>
    public FakeTimeProvider Time { get; } = new(Epoch);

    /// <summary>Troca ou acrescenta serviços do host, depois dos registros dele e na ordem das chamadas (SPEC-0031).</summary>
    /// <remarks>
    /// Vale o último registro. Deve ser chamado antes do primeiro uso do host. Credencial de teste é emitida para os
    /// esquemas reais (Staff, Guest, Tv); nunca registre um handler que ignore a autorização.
    /// </remarks>
    public void ConfigureServices(Action<IServiceCollection> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ThrowIfHostConfigured(nameof(ConfigureServices));

        _serviceChanges.Add(configure);
    }

    /// <summary>Muda uma configuração do host. Deve ser chamado antes do primeiro uso do host (SPEC-0034).</summary>
    public void UseSetting(string key, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        ThrowIfHostConfigured(nameof(UseSetting));

        _settings.Add((key, value));
    }

    /// <summary>Roda um comando de administração no host em memória; os argumentos vêm sem o <c>admin</c> (SPEC-0034).</summary>
    public async Task<AdminResult> RunAdminAsync(string[] args, string input = "")
    {
        using var reader = new StringReader(input);
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        await using var error = new StringWriter(CultureInfo.InvariantCulture);
        var exitCode = await Services.GetRequiredService<AdminCommandRunner>()
            .RunAsync(args, new AdminConsole(reader, output, error), CancellationToken.None);
        return new AdminResult(exitCode, output.ToString(), error.ToString());
    }

    /// <summary>Roda as tarefas diárias uma vez, na ordem; se alguma falhou, lança no fim, com o nome dela (SPEC-0034).</summary>
    public async Task RunDailyJobsAsync()
    {
        var failed = await Services.GetRequiredService<DailyJobRunner>().RunAsync(CancellationToken.None);
        if (failed.Count > 0)
        {
            throw new InvalidOperationException($"Tarefas diárias que falharam: {string.Join(", ", failed)}. O motivo está no log do host.");
        }
    }

    /// <summary>Encerra o host e apaga o banco que esta factory criou; o que veio de outra, pelo <see cref="UseSetting"/>, fica.</summary>
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync().ConfigureAwait(false);
        foreach (var connectionString in _databases)
        {
            await PostgresFixture.DropDatabaseAsync(connectionString).ConfigureAwait(false);
        }

        _databases.Clear();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _hostConfigured = true;

        builder.UseEnvironment(TestingEnvironment);
        if (!_settings.Exists(setting => string.Equals(setting.Key, ConnectionStringKey, StringComparison.OrdinalIgnoreCase)))
        {
            // Banco próprio desta factory, clonado do juker_template (síncrono: o host é construído de forma síncrona).
            var connectionString = _db.CreateDatabase();
            _databases.Add(connectionString);
            builder.UseSetting(ConnectionStringKey, connectionString);
        }

        builder.UseSetting(OutboxDispatcherKey, bool.FalseString);
        builder.UseSetting(MigrateOnStartupKey, bool.FalseString);
        builder.UseSetting(DailyJobsKey, bool.FalseString);

        // Por último: o que o teste pediu vale mais que os padrões acima.
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);

            foreach (var configure in _serviceChanges)
            {
                configure(services);
            }
        });
    }

    private void ThrowIfHostConfigured(string method)
    {
        if (_hostConfigured)
        {
            throw new InvalidOperationException($"{method} deve ser chamado antes de o host ser criado (CreateClient/Services).");
        }
    }
}
