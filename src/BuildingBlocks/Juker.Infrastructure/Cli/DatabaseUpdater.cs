using Juker.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Juker.Infrastructure.Cli;

/// <summary>Aplica as migrations de todos os módulos, na ordem do registro, um processo de cada vez (ADR-0025).</summary>
public sealed class DatabaseUpdater(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<DatabaseUpdater> logger)
{
    // Número qualquer, sempre o mesmo: é por ele que os processos se esperam.
    private const long LockKey = 340_025;

    private static readonly Action<ILogger, int, Exception?> LogChecked =
        LoggerMessage.Define<int>(LogLevel.Information, new EventId(1, nameof(LogChecked)), "Banco conferido, migrations aplicadas: {Count}");

    /// <summary>Espera quem já está atualizando o banco, sem limite de tempo, e aplica o que faltar.</summary>
    /// <exception cref="InvalidOperationException">O banco não responde, ou a migration de um módulo falhou.</exception>
    public async Task UpdateAsync(CancellationToken cancellationToken)
    {
        var connection = CreateConnection();
        await using (connection.ConfigureAwait(false))
        {
            await LockAsync(connection, cancellationToken).ConfigureAwait(false);
            try
            {
                var applied = await MigrateAsync(cancellationToken).ConfigureAwait(false);
                LogChecked(logger, applied, null);
            }
            finally
            {
                await UnlockAsync(connection).ConfigureAwait(false);
            }
        }
    }

    private NpgsqlConnection CreateConnection()
    {
        try
        {
            if (configuration.GetConnectionString("juker") is { Length: > 0 } connectionString)
            {
                return new NpgsqlConnection(connectionString);
            }
        }
        catch (ArgumentException)
        {
            // Some de propósito: a mensagem do Npgsql cita pedaços do texto, e a senha pode estar num deles.
        }

        throw new InvalidOperationException("Não foi possível conectar ao banco: a connection string 'juker' falta ou é inválida.");
    }

    // A trava do EF não basta: num banco vazio, dois processos brigariam para criar o schema.
    private static async Task LockAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            // CommandTimeout 0: quem está na frente leva o tempo que precisar.
            var command = new NpgsqlCommand("SELECT pg_advisory_lock($1)", connection) { CommandTimeout = 0 };
            await using (command.ConfigureAwait(false))
            {
                command.Parameters.AddWithValue(LockKey);
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException($"Não foi possível conectar ao banco: {exception.Message}", exception);
        }
    }

    // Fechar a conexão só a devolve ao pool, com a trava ainda presa.
    private static async Task UnlockAsync(NpgsqlConnection connection)
    {
        try
        {
            var command = new NpgsqlCommand("SELECT pg_advisory_unlock($1)", connection);
            await using (command.ConfigureAwait(false))
            {
                command.Parameters.AddWithValue(LockKey);
                await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is NpgsqlException or InvalidOperationException)
        {
            // A conexão caiu e a trava foi com ela. Lançar aqui esconderia a falha da migration.
        }
    }

    private async Task<int> MigrateAsync(CancellationToken cancellationToken)
    {
        var applied = 0;
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            foreach (var module in scope.ServiceProvider.GetServices<ModuleDbContextDescriptor>())
            {
                var context = (ModuleDbContext)scope.ServiceProvider.GetRequiredService(module.DbContextType);
                try
                {
                    var pending = await context.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false);
                    await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
                    applied += pending.Count();
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    throw new InvalidOperationException(
                        $"Não foi possível atualizar o banco do módulo {context.ModuleSchema}: {exception.Message}", exception);
                }
            }
        }

        return applied;
    }
}
