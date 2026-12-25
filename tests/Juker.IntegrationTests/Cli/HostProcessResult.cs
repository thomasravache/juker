namespace Juker.IntegrationTests.Cli;

/// <summary>Como terminou o processo do <see cref="HostProcess"/>, com o stdout e o stderr separados.</summary>
internal sealed record HostProcessResult(int ExitCode, string Output, string Error);
