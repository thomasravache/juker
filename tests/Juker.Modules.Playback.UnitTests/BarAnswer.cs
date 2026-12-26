namespace Juker.Modules.Playback.UnitTests;

/// <summary>A parte da resposta que sai da regra: o que toca, de que segundo e quanto falta para tentar de novo.</summary>
internal sealed record BarAnswer(string? Now, Guid? RequestId, double StartAt, int? RetryIn);
