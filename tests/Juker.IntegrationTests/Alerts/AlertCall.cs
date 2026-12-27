namespace Juker.IntegrationTests.Alerts;

/// <summary>Uma chamada recebida pelo destino dos avisos.</summary>
internal sealed record AlertCall(string Method, string Path, string? ContentType, string Body);
