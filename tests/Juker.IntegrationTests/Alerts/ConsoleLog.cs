using System.Collections.Concurrent;
using System.Globalization;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

namespace Juker.IntegrationTests.Alerts;

/// <summary>
/// O console do host, na memória: escreve cada registro com o formatador que a configuração do host escolhe para o console de
/// verdade, e só recebe o que passa pelos níveis dele.
/// </summary>
[ProviderAlias("Console")]
internal sealed class ConsoleLog : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<string> _lines = new();
    private ConsoleFormatter? _formatter;
    private IExternalScopeProvider? _scopes;

    /// <summary>As linhas como sairiam no console.</summary>
    public IReadOnlyList<string> Lines => [.. _lines];

    /// <summary>As linhas, que têm de ser JSON.</summary>
    public IReadOnlyList<ConsoleLine> Entries => [.. _lines.Select(ConsoleLine.Read)];

    /// <summary>Fica no lugar de todos os destinos de log do host.</summary>
    public void Attach(IServiceCollection services)
    {
        services.RemoveAll<ILoggerProvider>();
        services.AddSingleton<ILoggerProvider>(provider =>
        {
            var name = provider.GetRequiredService<IOptionsMonitor<ConsoleLoggerOptions>>().CurrentValue.FormatterName
                ?? ConsoleFormatterNames.Simple;
            _formatter = provider.GetServices<ConsoleFormatter>()
                .Last(formatter => string.Equals(formatter.Name, name, StringComparison.OrdinalIgnoreCase));
            return this;
        });
    }

    /// <summary>Alguma linha tem este texto.</summary>
    public void ShouldSay(string text) =>
        _lines.Should().Contain(line => TextOf(line).Contains(text, StringComparison.Ordinal), "o log diz \"{0}\"", text);

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose()
    {
        // Nada a liberar: as linhas continuam disponíveis depois de o host parar.
    }

    // No JSON a letra com acento pode sair com escape.
    private static string TextOf(string line) =>
        line.StartsWith('{') ? string.Join('\n', ConsoleLine.Read(line).Texts) : line;

    private sealed class Logger(ConsoleLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => log._scopes?.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            var entry = new LogEntry<TState>(logLevel, category, eventId, state, exception, formatter);
            log._formatter!.Write(in entry, log._scopes, writer);
            foreach (var line in writer.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                log._lines.Enqueue(line);
            }
        }
    }
}
