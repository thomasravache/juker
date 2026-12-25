namespace Juker.TestKit;

/// <summary>O que um comando de administração devolveu: código de saída, resultado e erros.</summary>
public sealed record AdminResult(int ExitCode, string Output, string Error);
