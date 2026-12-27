namespace Juker.Infrastructure.Telemetry;

/// <summary>O que uma linha de log leva de texto: a mensagem, os valores dela pelo nome e a exceção.</summary>
public sealed record LogLine(string Message, IReadOnlyList<KeyValuePair<string, string>> Data, string? Exception);
