namespace Juker.TestKit.E2E;

/// <summary>A música que a TV toca agora.</summary>
/// <param name="RequestId">O pedido.</param>
/// <param name="Provider">Quem fornece o vídeo.</param>
/// <param name="ExternalId">O código do vídeo no fornecedor.</param>
/// <param name="Title">O título.</param>
/// <param name="Artist">O artista.</param>
/// <param name="Kind"><c>clip</c>, <c>karaoke</c>, <c>lyric</c>, <c>live</c> ou <c>other</c>.</param>
/// <param name="Comanda">Nula é a playlist da casa.</param>
/// <param name="StartAt">De que ponto tocar, em segundos.</param>
public sealed record TvSong(
    Guid RequestId, string Provider, string ExternalId, string Title, string Artist, string Kind, int? Comanda, double StartAt);
