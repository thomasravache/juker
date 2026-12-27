using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A trava das músicas na mão de outra conexão, até o <see cref="ReleaseAsync"/>.</summary>
internal sealed class SongsLock : IAsyncDisposable
{
    // O número da trava que importação, resposta de busca, veto, limpeza e conferência dividem no banco (CatalogDbContext).
    private const long Key = 150_015;

    private readonly NpgsqlDataSource _database;
    private readonly NpgsqlConnection _holder;
    private readonly NpgsqlTransaction _transaction;

    private SongsLock(NpgsqlDataSource database, NpgsqlConnection holder, NpgsqlTransaction transaction) =>
        (_database, _holder, _transaction) = (database, holder, transaction);

    public static async Task<SongsLock> TakeAsync(JukerApiFactory factory)
    {
        var ct = TestContext.Current.CancellationToken;
        var database = NpgsqlDataSource.Create(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!);
        var holder = await database.OpenConnectionAsync(ct);
        var transaction = await holder.BeginTransactionAsync(ct);
        await using var take = new NpgsqlCommand($"SELECT pg_advisory_xact_lock({Key})", holder, transaction);
        await take.ExecuteNonQueryAsync(ct);
        return new SongsLock(database, holder, transaction);
    }

    /// <summary>Espera todas estas operações entrarem na fila da trava; a que acaba sem esperar reprova o teste.</summary>
    public async Task ShouldHoldAsync(params Task[] operations)
    {
        var ct = TestContext.Current.CancellationToken;
        await Eventually.UntilAsync(
            $"{operations.Length} operações esperam a trava, ou alguma acaba",
            async () => Array.Exists(operations, operation => operation.IsCompleted) || await CountWaitingAsync(ct) >= operations.Length,
            TimeSpan.FromSeconds(30),
            ct);
        operations.Should().OnlyContain(operation => !operation.IsCompleted, "todas esperam quem está com a trava");
    }

    public Task ReleaseAsync() => _transaction.CommitAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        await _transaction.DisposeAsync();
        await _holder.DisposeAsync();
        await _database.DisposeAsync();
    }

    // Só neste banco: os outros testes têm as travas deles.
    private async Task<long> CountWaitingAsync(CancellationToken ct)
    {
        await using var command = _database.CreateCommand(
            """
            SELECT count(*) FROM pg_locks
            WHERE locktype = 'advisory' AND NOT granted
                AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
            """);
        return (long)(await command.ExecuteScalarAsync(ct))!;
    }
}
