namespace Juker.IntegrationTests.Host;

/// <summary>Corpo que a rota de prova recebe e devolve igual.</summary>
internal sealed record ProbeRequest(ProbeReason Reason, int Position);
