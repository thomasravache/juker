namespace Juker.IntegrationTests.Package;

/// <summary>O que a pessoa digita quando a pergunta combina com <paramref name="When"/>.</summary>
/// <param name="Send">O que ela digita, sem o Enter.</param>
/// <param name="Times">Quantas vezes ela responde isso.</param>
internal sealed record ComputerReply(string When, string Send, int Times = 1);
