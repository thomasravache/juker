namespace Juker.CiTests.Publishing;

/// <summary>O que a pessoa digita quando a pergunta combina com <paramref name="When"/>.</summary>
/// <param name="When">A expressão que a última linha da tela tem de conter.</param>
/// <param name="Send">O que ela digita, com o Enter.</param>
/// <param name="Times">Quantas vezes ela responde isso.</param>
/// <param name="Before">Um comando que roda depois da pergunta e antes da resposta: o que os outros fazem enquanto ela pensa.</param>
internal sealed record Reply(string When, string Send, int Times = 1, IReadOnlyList<string>? Before = null);
