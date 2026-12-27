namespace Juker.TestKit.E2E;

/// <summary>Uma das próximas músicas.</summary>
/// <param name="Title">O título.</param>
/// <param name="Artist">O artista.</param>
/// <param name="Comanda">A comanda que pediu.</param>
/// <param name="Score">Os votos a favor menos os votos contra.</param>
public sealed record TvNextSong(string Title, string Artist, int? Comanda, int Score = 0);
