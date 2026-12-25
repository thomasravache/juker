using System.Net;
using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TestModules.Outbox;
using TestModules.Outbox.Plain;
using Xunit;

namespace Juker.IntegrationTests.Cli;

[Trait("Category", "Integration")]
public sealed class DatabasePreparationTests(PostgresFixture db)
{
    private const string OutboxSchema = OutboxTestDbContext.SchemaName;
    private const string PlainSchema = PlainTestDbContext.SchemaName;
    private const string MigrateOnStartup = "Database:MigrateOnStartup";

    private static readonly Uri Live = new("/health/live", UriKind.Relative);

    // Só contra impasse: cada espera termina pela condição.
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-01")]
    public async Task Host_atualiza_o_banco_antes_de_atender_e_a_segunda_subida_nao_muda_nada()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado um banco sem os schemas dos dois módulos de teste
        var connectionString = await db.CreateDatabaseAsync();
        (await SchemasAsync(connectionString, ct)).Should().BeEmpty();

        // Quando o host sobe sem a chave, então as tabelas dos dois existem quando ele responde
        await using var first = new ModuleHostFactory(connectionString, AddOutboxThenPlain);
        await AssertLiveAsync(await first.StartAsync(ct), ct);
        (await ModuleTables.NamesAsync(connectionString, OutboxSchema, ct)).Should().Equal("inbox_messages", "items", "outbox_messages");
        (await ModuleTables.NamesAsync(connectionString, PlainSchema, ct)).Should().Equal("items");
        var outboxHistory = await ModuleTables.HistoryAsync(connectionString, OutboxSchema, ct);
        var plainHistory = await ModuleTables.HistoryAsync(connectionString, PlainSchema, ct);
        outboxHistory.Should().NotBeEmpty();
        plainHistory.Should().NotBeEmpty();

        // E uma segunda subida, com a primeira ainda no ar, deixa o histórico igual
        await using var second = new ModuleHostFactory(connectionString, AddOutboxThenPlain);
        await AssertLiveAsync(await second.StartAsync(ct), ct);
        (await ModuleTables.HistoryAsync(connectionString, OutboxSchema, ct)).Should().Equal(outboxHistory);
        (await ModuleTables.HistoryAsync(connectionString, PlainSchema, ct)).Should().Equal(plainHistory);
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-01")]
    public async Task Com_a_chave_falsa_o_host_sobe_sem_criar_nada()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado que, com a chave verdadeira, o host cria os dois schemas
        var migrated = await db.CreateDatabaseAsync();
        await using (var host = new ModuleHostFactory(migrated, AddOutboxThenPlain, (MigrateOnStartup, "true")))
        {
            await AssertLiveAsync(await host.StartAsync(ct), ct);
            (await SchemasAsync(migrated, ct)).Should().Equal(OutboxSchema, PlainSchema);
        }

        // Quando a chave é falsa, em outro banco, então ele sobe e não cria nenhum
        var untouched = await db.CreateDatabaseAsync();
        await using (var host = new ModuleHostFactory(untouched, AddOutboxThenPlain, (MigrateOnStartup, "false")))
        {
            await AssertLiveAsync(await host.StartAsync(ct), ct);
            (await SchemasAsync(untouched, ct)).Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-02")]
    public async Task Quatro_hosts_subindo_ao_mesmo_tempo_num_banco_vazio_aplicam_cada_migration_uma_vez()
    {
        const int Hosts = 4;
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await db.CreateDatabaseAsync();

        // Dado quatro hosts que se esperam no último passo antes de mexer no banco
        using var together = new Barrier(Hosts);
        var factories = Enumerable.Range(0, Hosts)
            .Select(_ => new ModuleHostFactory(connectionString, services =>
            {
                AddOutboxThenPlain(services);
                together.SignalAndWait(Timeout, ct).Should().BeTrue("os quatro hosts chegam juntos");
            }))
            .ToList();
        try
        {
            // Quando sobem ao mesmo tempo, então todos respondem
            var clients = await Task.WhenAll(factories.Select(factory => factory.StartAsync(ct)));
            foreach (var client in clients)
            {
                await AssertLiveAsync(client, ct);
            }

            // E cada migration aparece uma vez no histórico do seu módulo
            (await ModuleTables.HistoryAsync(connectionString, OutboxSchema, ct)).Should().ContainSingle();
            (await ModuleTables.HistoryAsync(connectionString, PlainSchema, ct)).Should().ContainSingle();
        }
        finally
        {
            foreach (var factory in factories)
            {
                await factory.DisposeAsync();
            }
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-02")]
    public async Task Quem_chega_com_outro_processo_atualizando_espera_mais_que_o_limite_de_um_comando_do_banco()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await db.CreateDatabaseAsync();

        // Dado um host parado no meio da migration: o schema que ele quer criar está numa transação aberta do teste
        await using var blocker = new NpgsqlConnection(connectionString);
        await blocker.OpenAsync(ct);
        await using var transaction = await blocker.BeginTransactionAsync(ct);
        await using (var create = new NpgsqlCommand($"CREATE SCHEMA {OutboxSchema}", blocker, transaction))
        {
            await create.ExecuteNonQueryAsync(ct);
        }

        await using var first = new ModuleHostFactory(WithCommandTimeout(connectionString, 300), AddOutboxThenPlain);
        var firstStart = first.StartAsync(ct);
        await WaitForLockAsync(connectionString, "wait_event <> 'advisory'", TimeSpan.Zero, firstStart, ct);

        // Quando outro host chega, com limite de 10 s por comando, então 12 s depois ele ainda espera a vez
        await using var second = new ModuleHostFactory(WithCommandTimeout(connectionString, 10), AddOutboxThenPlain);
        var secondStart = second.StartAsync(ct);
        await WaitForLockAsync(connectionString, "wait_event = 'advisory'", TimeSpan.FromSeconds(12), secondStart, ct);

        // E, quando o primeiro termina, os dois sobem com cada migration aplicada uma vez
        await transaction.RollbackAsync(ct);
        await AssertLiveAsync(await firstStart, ct);
        await AssertLiveAsync(await secondStart, ct);
        (await ModuleTables.HistoryAsync(connectionString, OutboxSchema, ct)).Should().ContainSingle();
        (await ModuleTables.HistoryAsync(connectionString, PlainSchema, ct)).Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-03")]
    public async Task Migration_que_falha_nao_deixa_o_host_subir_e_o_modulo_anterior_fica_atualizado()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await DatabaseWithPlainItemsAsync(ct);

        // Quando o host sobe com o outbox_test antes do plain_test, que vai falhar
        await using var factory = new ModuleHostFactory(connectionString, AddOutboxThenPlain);
        var failure = await StartFailureAsync(factory, ct);

        // Então a mensagem diz o módulo e o motivo, e o outbox_test ficou atualizado
        failure.Message.Should().StartWith("Não foi possível atualizar o banco do módulo plain_test: ").And.Contain("\"items\"");
        (await ModuleTables.HistoryAsync(connectionString, OutboxSchema, ct)).Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-03")]
    public async Task Depois_da_migration_que_falha_os_modulos_seguintes_nem_comecam()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await DatabaseWithPlainItemsAsync(ct);

        // Quando o plain_test, que vai falhar, vem antes do outbox_test
        await using var factory = new ModuleHostFactory(connectionString, services => services
            .AddModuleDbContext<PlainTestDbContext>()
            .AddModuleDbContext<OutboxTestDbContext>());
        var failure = await StartFailureAsync(factory, ct);

        // Então o outbox_test nem começou
        failure.Message.Should().StartWith("Não foi possível atualizar o banco do módulo plain_test: ");
        (await ModuleTables.SchemaExistsAsync(connectionString, OutboxSchema, ct)).Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-03")]
    public async Task Com_o_banco_fora_do_ar_o_host_nao_sobe_e_a_senha_nao_aparece()
    {
        var ct = TestContext.Current.CancellationToken;
        var password = Guid.NewGuid().ToString("N");
        using var port = LocalPort.Closed();

        await using var factory = new ModuleHostFactory(port.Database(password), AddOutboxThenPlain);
        var failure = await StartFailureAsync(factory, ct);

        failure.Message.Should().StartWith("Não foi possível conectar ao banco: ");
        failure.ToString().Should().NotContain(password);
    }

    private static void AddOutboxThenPlain(IServiceCollection services) => services
        .AddModuleDbContext<OutboxTestDbContext>()
        .AddModuleDbContext<PlainTestDbContext>();

    private static async Task AssertLiveAsync(HttpClient client, CancellationToken ct)
    {
        using (client)
        {
            using var response = await client.GetAsync(Live, ct);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    private static async Task<InvalidOperationException> StartFailureAsync(ModuleHostFactory factory, CancellationToken ct)
    {
        var start = async () =>
        {
            using var client = await factory.StartAsync(ct);
        };
        return (await start.Should().ThrowExactlyAsync<InvalidOperationException>()).Which;
    }

    private static async Task<IReadOnlyList<string>> SchemasAsync(string connectionString, CancellationToken ct)
    {
        var schemas = new List<string>();
        foreach (var schema in new[] { OutboxSchema, PlainSchema })
        {
            if (await ModuleTables.SchemaExistsAsync(connectionString, schema, ct))
            {
                schemas.Add(schema);
            }
        }

        return schemas;
    }

    // A tabela que a migration do plain_test quer criar já existe, feita à mão.
    private async Task<string> DatabaseWithPlainItemsAsync(CancellationToken ct)
    {
        var connectionString = await db.CreateDatabaseAsync();
        await ModuleTables.ExecuteAsync(connectionString, $"CREATE SCHEMA {PlainSchema}; CREATE TABLE {PlainSchema}.items (id uuid)", ct);
        return connectionString;
    }

    private static string WithCommandTimeout(string connectionString, int seconds) =>
        new NpgsqlConnectionStringBuilder(connectionString) { CommandTimeout = seconds }.ConnectionString;

    /// <summary>Espera um comando deste banco estar parado numa trava há pelo menos <paramref name="age"/>, com o host ainda subindo.</summary>
    private static async Task WaitForLockAsync(
        string connectionString, string waitingFor, TimeSpan age, Task<HttpClient> start, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await Eventually.UntilAsync(
            $"um comando parado na trava há {age}",
            async () =>
            {
                start.IsCompleted.Should().BeFalse("o host espera o outro processo acabar ({0})", start.Exception?.InnerException?.Message);
                await using var command = dataSource.CreateCommand(
                    "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE datname = current_database() AND state = 'active' " +
                    $"AND wait_event_type = 'Lock' AND {waitingFor} AND clock_timestamp() - query_start >= $1)");
                command.Parameters.AddWithValue(age);
                return (bool)(await command.ExecuteScalarAsync(ct))!;
            },
            Timeout,
            ct);
    }
}
