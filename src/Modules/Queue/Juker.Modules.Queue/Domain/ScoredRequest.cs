namespace Juker.Modules.Queue.Domain;

/// <summary>Um pedido e o saldo dele: os votos a favor menos os votos contra.</summary>
internal sealed record ScoredRequest(SongRequest Request, int Score);
