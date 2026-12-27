using System.Buffers;
using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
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

    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    // O texto da mensagem antes dos valores, que o ILogger põe junto com eles.
    private const string OriginalFormat = "{OriginalFormat}";

    // Letra com acento sai como é, para quem lê no terminal. Aspas e quebra de linha continuam com escape.
    private static readonly JsonWriterOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly LogRedactor _redactor;
    private readonly TimeProvider _time;

    public JsonLogFormatter(LogRedactor redactor, TimeProvider timeProvider)
        : base(FormatterName)
    {
        ArgumentNullException.ThrowIfNull(redactor);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _redactor = redactor;
        _time = timeProvider;
    }

    public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter)
    {
        ArgumentNullException.ThrowIfNull(textWriter);

        var line = _redactor.Redact(new LogLine(
            logEntry.Formatter?.Invoke(logEntry.State, logEntry.Exception) ?? "", DataOf(logEntry.State), logEntry.Exception?.ToString()));
        var request = new RequestFields();
        scopeProvider?.ForEachScope(static (scope, fields) => fields.Read(scope), request);

        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer, Json))
        {
            json.WriteStartObject();
            json.WriteString("time", _time.GetUtcNow().UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture));
            json.WriteString("level", logEntry.LogLevel.ToString());
            WriteText(json, "category", logEntry.Category);
            WriteText(json, "message", line.Message);
            WriteText(json, "requestId", request.RequestId);
            WriteText(json, "venueId", request.VenueId);
            if (line.Data.Count > 0)
            {
                json.WriteStartObject("data");
                foreach (var (name, value) in line.Data)
                {
                    json.WriteString(name, value);
                }

                json.WriteEndObject();
            }

            WriteText(json, "exception", line.Exception);
            json.WriteEndObject();
        }

        textWriter.Write(Encoding.UTF8.GetString(buffer.WrittenSpan));
        textWriter.Write('\n');
    }

    private static void WriteText(Utf8JsonWriter json, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            json.WriteString(name, value);
        }
    }

    private static List<KeyValuePair<string, string>> DataOf<TState>(TState state)
    {
        List<KeyValuePair<string, string>> data = [];
        if (state is IEnumerable<KeyValuePair<string, object?>> values)
        {
            foreach (var (name, value) in values)
            {
                if (!string.Equals(name, OriginalFormat, StringComparison.Ordinal) && TextOf(value) is { Length: > 0 } text)
                {
                    data.Add(KeyValuePair.Create(name, text));
                }
            }
        }

        return data;
    }

    // Lista sai como na mensagem, com vírgulas: assim o redator acha nela o valor de um campo secreto.
    private static string? TextOf(object? value) => value is IEnumerable items and not string
        ? string.Join(", ", items.Cast<object?>().Select(item => item ?? "(null)"))
        : Convert.ToString(value, CultureInfo.InvariantCulture);

    /// <summary>A requisição e o bar, do escopo de fora para o de dentro: vale o último.</summary>
    private sealed class RequestFields
    {
        public string? RequestId { get; private set; }

        public string? VenueId { get; private set; }

        public void Read(object? scope)
        {
            if (scope is not IEnumerable<KeyValuePair<string, object?>> fields)
            {
                return;
            }

            foreach (var (name, value) in fields)
            {
                switch (name)
                {
                    case nameof(RequestId):
                        RequestId = TextOf(value);
                        break;
                    case nameof(VenueId):
                        VenueId = TextOf(value);
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
