namespace Juker.TestKit.E2E;

/// <summary>O que um comando de administração devolveu no servidor do E2E: código de saída, resultado e erros.</summary>
public sealed record AdminResult(int ExitCode, string Output, string Error);
