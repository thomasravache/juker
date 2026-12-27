#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0008): lança NotImplementedException até a implementação
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace Juker.Infrastructure.Telemetry;

/// <summary>
/// Escreve cada registro como um objeto JSON numa linha só, já sem os segredos (SPEC-0008). O <c>requestId</c> e o
/// <c>venueId</c> vêm dos campos <c>RequestId</c> e <c>VenueId</c> dos escopos.
/// </summary>
public sealed class JsonLogFormatter : ConsoleFormatter
{
    public const string FormatterName = "juker";

    public JsonLogFormatter(LogRedactor redactor, TimeProvider timeProvider)
        : base(FormatterName)
    {
        ArgumentNullException.ThrowIfNull(redactor);
        ArgumentNullException.ThrowIfNull(timeProvider);
    }

    public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter) =>
        throw new NotImplementedException();
}
