using Juker.Infrastructure.Security;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>Lê o banco do host inteiro como texto, para o teste não depender dos nomes de tabela e coluna do módulo.</summary>
internal static class DatabaseRows
{
    public static async Task<IReadOnlyList<DatabaseRow>> ReadAsync(JukerApiFactory factory)
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;
        await using var dataSource = NpgsqlDataSource.Create(connectionString);

        var tables = await ReadTextAsync(
            dataSource,
            "SELECT format('%I.%I', schemaname, tablename) FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema') ORDER BY 1",
            ct);
        var rows = new List<DatabaseRow>();
        foreach (var table in tables)
        {
            var texts = await ReadTextAsync(dataSource, $"SELECT line::text FROM {table} AS line", ct);
            rows.AddRange(texts.Select(text => new DatabaseRow(table, text)));
        }

        return rows;
    }

    /// <summary>O hash do código de sessão como o Postgres escreve uma coluna de bytes.</summary>
    public static string HashText(string token) => Convert.ToHexStringLower(SessionToken.Hash(token));

    private static async Task<List<string>> ReadTextAsync(NpgsqlDataSource dataSource, string sql, CancellationToken ct)
    {
        var values = new List<string>();
        await using var command = dataSource.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }
}
