using Microsoft.Extensions.Logging;

namespace Juker.BuildingBlocks.UnitTests.Cli;

/// <summary>Um registro guardado pelo <see cref="RecordedLog"/>.</summary>
internal sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
