namespace Juker.TestKit.E2E;

/// <summary>O que a TV manda em <c>POST /api/v1/tv/sync</c>, sempre com os seis campos (SPEC-0020, seção 6).</summary>
/// <param name="Playing">O pedido que ela carregou, ou nulo.</param>
/// <param name="State"><c>idle</c>, <c>loading</c>, <c>playing</c>, <c>paused</c>, <c>ended</c> ou <c>failed</c>.</param>
/// <param name="Position">Ponto do vídeo, em segundos.</param>
/// <param name="Played">Segundos já tocados desde que ela carregou o pedido.</param>
/// <param name="Failure"><c>unavailable</c>, <c>broken</c> ou <c>stalled</c>, só com <c>failed</c>.</param>
/// <param name="Problem"><c>soundBlocked</c>, <c>playerNotReady</c> ou nulo.</param>
public sealed record TvBeat(
    Guid? Playing = null, string State = "idle", double Position = 0, double Played = 0, string? Failure = null, string? Problem = null);
