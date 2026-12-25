using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Juker.IntegrationTests.Testing;

/// <summary>Guarda na memória o que o host escreveu no log, já com os níveis da configuração dele aplicados.</summary>
internal sealed class RecordingLoggerProvider : ILoggerProvider
{
    private const string EntityFrameworkCategory = "Microsoft.EntityFrameworkCore";

    private readonly ConcurrentQueue<LogRecord> _records = new();

    public IReadOnlyList<LogRecord> Records => [.. _records];

    /// <summary>Os registros de erro ou mais graves, de qualquer categoria.</summary>
    public IReadOnlyList<LogRecord> Errors => [.. _records.Where(record => record.Level >= LogLevel.Error)];

    /// <summary>Os registros do EF.</summary>
    public IReadOnlyList<LogRecord> EntityFramework =>
        [.. _records.Where(record => record.Category.StartsWith(EntityFrameworkCategory, StringComparison.Ordinal))];

    public ILogger CreateLogger(string categoryName) => new RecordingLogger(categoryName, _records);

    public void Dispose()
    {
        // Nada a liberar: os registros continuam disponíveis depois de o host parar.
    }
}
