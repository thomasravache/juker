using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using TestModules.Outbox;
using Xunit;

namespace Juker.IntegrationTests.BuildingBlocks;

[Trait("Category", "Integration")]
public sealed class EntityFrameworkLoggingTests(PostgresFixture db)
{
    // O EF dá erro a partir do 21º provedor interno no mesmo processo.
    private const int Providers = 25;

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-04")]
    public async Task Consulta_que_falha_aparece_no_log_sem_o_valor_do_parametro_e_a_que_da_certo_nao_aparece()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado o host com os níveis de log do appsettings.json e um módulo cuja tabela ainda não existe
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services =>
        {
            services.AddSingleton<ILoggerProvider>(logs);
            services.AddSingleton<ITenantContext>(new FixedTenantContext(new VenueId(Guid.NewGuid())));
            services.AddModuleDbContext<OutboxTestDbContext>();
        });

        // Variável, e não constante: só assim o EF manda o valor como parâmetro.
        var secret = "segredo-123";

        // Contexto novo a cada consulta: depois de uma falha, o EF deixa de registrar os comandos daquele contexto por 1 segundo.
        var query = async () =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<OutboxTestDbContext>();
            return await context.Items.Where(item => item.Name == secret).ToListAsync(ct);
        };

        // Quando a consulta falha
        (await query.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.UndefinedTable);

        // Então o log do host tem o erro do EF, e em nenhum registro aparece o valor do parâmetro
        logs.EntityFramework.Should().Contain(record => record.Level == LogLevel.Error);
        logs.Records.Should().NotContain(record => record.FullText.Contains(secret, StringComparison.Ordinal));

        // E, com a tabela criada, a mesma consulta dá certo sem deixar registro
        await MigrateAsync(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!, ct);
        var before = logs.EntityFramework.Count;
        (await query()).Should().BeEmpty();
        logs.EntityFramework.Should().HaveCount(before);
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-04")]
    public async Task Vinte_e_cinco_provedores_de_servico_no_mesmo_processo_usam_o_modulo_com_log_e_sem_erro()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado o banco com a migration do módulo
        var connectionString = await db.CreateDatabaseAsync();
        await MigrateAsync(connectionString, ct);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:juker"] = connectionString })
            .Build();

        // Quando provedores criados em sequência, cada um com o próprio log, usam o módulo
        for (var number = 1; number <= Providers; number++)
        {
            using var logs = new RecordingLoggerProvider();
            await using var provider = new ServiceCollection()
                .AddSingleton<IConfiguration>(configuration)
                .AddLogging(logging => logging.AddProvider(logs))
                .AddSingleton<ITenantContext>(new FixedTenantContext(new VenueId(Guid.NewGuid())))
                .AddJukerInfrastructure(configuration)
                .AddModuleDbContext<OutboxTestDbContext>()
                .BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();

            // Então a consulta dá certo e o SQL chega ao log daquele provedor
            var count = await scope.ServiceProvider.GetRequiredService<OutboxTestDbContext>().Items.CountAsync(ct);
            count.Should().Be(0);
            logs.EntityFramework.Should().Contain(
                record => record.Message.Contains("outbox_test.items", StringComparison.Ordinal), "o provedor {0} tem o log do EF", number);
        }
    }

    // Fora do host, para a migration não aparecer no log dele.
    private static async Task MigrateAsync(string connectionString, CancellationToken ct)
    {
        var options = new DbContextOptionsBuilder<OutboxTestDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", OutboxTestDbContext.SchemaName))
            .Options;
        await using var context = new OutboxTestDbContext(options, new FixedTenantContext(null));
        await context.Database.MigrateAsync(ct);
    }
}
