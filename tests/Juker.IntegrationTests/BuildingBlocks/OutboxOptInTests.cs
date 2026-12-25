using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using TestModules.Outbox;
using TestModules.Outbox.Plain;
using Xunit;

namespace Juker.IntegrationTests.BuildingBlocks;

[Trait("Category", "Integration")]
public sealed class OutboxOptInTests(PostgresFixture db)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-01")]
    public async Task Modulo_sem_outbox_nao_tem_as_tabelas_nem_recebe_consulta_do_dispatcher()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado os dois módulos com as migrations aplicadas e o dispatcher ligado a cada 50 ms
        var connectionString = await db.CreateDatabaseAsync();
        await PlainModule.MigrateAsync(connectionString, ct);
        var probe = new ConsumerProbe(TimeProvider.System);
        using var logs = new RecordingLoggerProvider();
        var venue = new VenueId(Guid.NewGuid());
        await using var host = await OutboxTestHost.StartAsync(
            connectionString,
            new OutboxTestHostOptions(probe, DispatcherEnabled: true, Tenant: venue, IntervalMs: 50, Configure: services =>
            {
                services.AddSingleton<ILoggerProvider>(logs);
                services.AddModuleDbContext<PlainTestDbContext>();
            }),
            ct);

        // Quando dois eventos do outbox_test são gravados, um depois da entrega do outro (o dispatcher deu uma volta inteira)
        for (var sequence = 1; sequence <= 2; sequence++)
        {
            var expected = Enumerable.Repeat("processed", sequence);
            await host.PublishAsync(venue, [new DrainEvent(Guid.NewGuid(), TimeProvider.System.GetUtcNow(), sequence)], ct);

            // Pela tabela, e não pelo probe, que avisa antes de o dispatcher gravar: drenar nesse intervalo repetiria a entrega
            await Eventually.UntilAsync(
                $"entrega {sequence} gravada no outbox",
                async () => (await OutboxTables.OutboxAsync(connectionString, ct)).Select(row => row.Status).SequenceEqual(expected, StringComparer.Ordinal),
                Timeout,
                ct);
        }

        // Então são entregues uma vez cada, e drenar na mão também pula o módulo sem outbox
        (await host.Services.GetRequiredService<IOutboxDrainer>().DrainAsync(ct)).Should().Be(0);
        probe.Of<DrainConsumer>().Select(delivery => delivery.Succeeded).Should().Equal(true, true);

        // E o plain_test só tem as tabelas dele
        (await TablesAsync(connectionString, PlainTestDbContext.SchemaName, ct)).Should().Equal("__EFMigrationsHistory", "items");

        // E o log do EF tem o SQL do outbox_test, mas nenhum que cite o plain_test
        logs.EntityFramework.Should().Contain(record => record.Message.Contains("outbox_test.outbox_messages", StringComparison.Ordinal));
        logs.Records.Should().NotContain(record => record.FullText.Contains(PlainTestDbContext.SchemaName, StringComparison.Ordinal));
    }

    private static async Task<IReadOnlyList<string>> TablesAsync(string connectionString, string schema, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(
            "SELECT table_name::text COLLATE \"C\" FROM information_schema.tables WHERE table_schema = $1 ORDER BY 1");
        command.Parameters.AddWithValue(schema);
        await using var reader = await command.ExecuteReaderAsync(ct);

        var tables = new List<string>();
        while (await reader.ReadAsync(ct))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }
}
