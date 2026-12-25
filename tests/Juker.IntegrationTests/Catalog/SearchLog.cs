using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Guarda as linhas "busca sem resultado" que o host escreveu no log, com os níveis da configuração dele.</summary>
internal sealed class SearchLog : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<(LogLevel Level, string Text)> _lines = new();

    public IReadOnlyList<(LogLevel Level, string Text)> Lines => [.. _lines];

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        var text = formatter(state, exception);
        if (text.Contains("busca sem resultado", StringComparison.OrdinalIgnoreCase))
        {
            _lines.Enqueue((logLevel, text));
        }
    }

    public void Dispose()
    {
        // Nada a liberar: as linhas continuam disponíveis depois de o host parar.
    }
}
