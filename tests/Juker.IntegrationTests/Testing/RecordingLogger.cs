using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Juker.IntegrationTests.Testing;

/// <summary>Logger de uma categoria do <see cref="RecordingLoggerProvider"/>.</summary>
internal sealed class RecordingLogger(string category, ConcurrentQueue<LogRecord> records) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        records.Enqueue(new LogRecord(category, logLevel, formatter(state, exception), exception));
    }
}
