using Microsoft.Extensions.Logging;

namespace Juker.IntegrationTests.Testing;

/// <summary>Um registro de log guardado pelo <see cref="RecordingLoggerProvider"/>.</summary>
internal sealed record LogRecord(string Category, LogLevel Level, string Message, Exception? Exception)
{
    /// <summary>Tudo o que um log de texto mostraria: a mensagem e a exceção com a pilha.</summary>
    public string FullText => $"{Message}\n{Exception}";
}
