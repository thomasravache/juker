namespace Juker.Modules.Queue.Contracts;

/// <summary>Quem votou contra um pedido. É só para a equipe.</summary>
/// <param name="Comanda">A comanda que pediu.</param>
/// <param name="VotedOut">Se o pedido já saiu pelos votos; falso enquanto espera.</param>
/// <param name="Against">As comandas que votaram contra, em ordem crescente.</param>
public sealed record VotesAgainst(Guid RequestId, string Title, int Comanda, bool VotedOut, IReadOnlyList<int> Against);
