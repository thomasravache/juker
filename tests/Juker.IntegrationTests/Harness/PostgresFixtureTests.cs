using AwesomeAssertions;
using Juker.TestKit;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Harness;

[Trait("Category", "Integration")]
public sealed class PostgresFixtureTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0031:IT-03")]
    public async Task Postgres_dos_testes_aceita_500_conexoes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o Postgres da PostgresFixture
        await using var dataSource = NpgsqlDataSource.Create(await db.CreateDatabaseAsync());

        // Quando SHOW max_connections roda, então responde 500
        await using var command = dataSource.CreateCommand("SHOW max_connections");
        (await command.ExecuteScalarAsync(cancellationToken)).Should().Be("500");
    }
}
