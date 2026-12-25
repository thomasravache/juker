using Npgsql;

namespace Juker.IntegrationTests.Cli;

/// <summary>Lê direto no Postgres o que as migrations de um módulo deixaram. O schema vem sempre de uma constante do teste.</summary>
internal static class ModuleTables
{
    public static async Task<bool> SchemaExistsAsync(string connectionString, string schema, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("SELECT EXISTS (SELECT 1 FROM pg_namespace WHERE nspname = $1)");
        command.Parameters.AddWithValue(schema);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    /// <summary>As tabelas do schema, sem a do histórico; vazio se ele não existe.</summary>
    public static async Task<IReadOnlyList<string>> NamesAsync(string connectionString, string schema, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(
            "SELECT tablename FROM pg_tables WHERE schemaname = $1 AND tablename <> '__EFMigrationsHistory' ORDER BY tablename");
        command.Parameters.AddWithValue(schema);
        return await ReadAsync(command, ct);
    }

    /// <summary>As linhas do histórico de migrations do módulo; vazio se ele não existe.</summary>
    public static async Task<IReadOnlyList<string>> HistoryAsync(string connectionString, string schema, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using (var exists = dataSource.CreateCommand("SELECT to_regclass($1) IS NOT NULL"))
        {
            exists.Parameters.AddWithValue($"{schema}.\"__EFMigrationsHistory\"");
            if (!(bool)(await exists.ExecuteScalarAsync(ct))!)
            {
                return [];
            }
        }

        await using var command = dataSource.CreateCommand(
            $"SELECT \"MigrationId\" || ' ' || \"ProductVersion\" FROM {schema}.\"__EFMigrationsHistory\" ORDER BY 1");
        return await ReadAsync(command, ct);
    }

    public static async Task ExecuteAsync(string connectionString, string sql, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<IReadOnlyList<string>> ReadAsync(NpgsqlCommand command, CancellationToken ct)
    {
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<string>();
        while (await reader.ReadAsync(ct))
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }
}
