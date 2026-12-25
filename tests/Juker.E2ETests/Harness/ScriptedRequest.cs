namespace Juker.E2ETests.Harness;

/// <summary>Um pedido que o <see cref="ScriptedServer"/> recebeu.</summary>
internal sealed record ScriptedRequest(string Line, string Body, string Cookie);
