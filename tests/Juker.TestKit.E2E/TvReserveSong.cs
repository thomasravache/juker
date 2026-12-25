namespace Juker.TestKit.E2E;

/// <summary>Uma música da playlist da casa, para a TV tocar sem conexão.</summary>
/// <param name="Provider">Quem fornece o vídeo.</param>
/// <param name="ExternalId">O código do vídeo no fornecedor.</param>
/// <param name="Title">O título.</param>
/// <param name="Artist">O artista.</param>
public sealed record TvReserveSong(string Provider, string ExternalId, string Title, string Artist);
