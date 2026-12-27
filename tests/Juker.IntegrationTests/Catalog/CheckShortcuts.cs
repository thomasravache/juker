using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.AspNetCore.WebUtilities;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A conferência do catálogo num host que fala com as gravações <c>youtube-check-*</c> (SPEC-0038).</summary>
internal static class CheckShortcuts
{
    /// <summary>
    /// As seis músicas dos testes, todas da casa, com os dados que as gravações dão a cada vídeo. Só o título da primeira foi
    /// corrigido por uma pessoa: o YouTube a chama de "Evidências (Clipe Oficial)".
    /// </summary>
    public static readonly string SixSongs = CatalogShortcuts.Sheet(
        "Evidências;Chitãozinho & Xororó;clipe;confereA001;4:38;sim",
        "Boate Azul;Bruno & Marrone;karaoke;confereB001;3:50;sim",
        "Fio de Cabelo;Canal Sertanejo;clipe;confereC001;4:05;sim",
        "Pense em Mim;Leandro & Leonardo;letra;confereD001;3:30;sim",
        "Borbulhas de Amor;Fagner;clipe;confereE001;4:12;sim",
        "Garçom;Reginaldo Rossi;ao-vivo;confereF001;4:20;sim");

    /// <summary>Os códigos de <see cref="SixSongs"/> como a chamada os leva, na ordem da planilha.</summary>
    public const string SixCodes = "confereA001,confereB001,confereC001,confereD001,confereE001,confereF001";

    /// <summary>
    /// Aponta o host para as gravações deste caminho. Vários testes perguntam pelos mesmos códigos e recebem respostas diferentes.
    /// </summary>
    public static JukerApiFactory UseRecordings(this JukerApiFactory factory, FakeHttpServer youtube, string path) =>
        factory.UseYouTube(new Uri(youtube.BaseUrl, $"{path}/youtube/v3/"));

    /// <summary>Os códigos de cada chamada, na ordem de chegada, como a chamada os levou.</summary>
    public static IReadOnlyList<string> AskedCodes(this FakeHttpServer youtube) =>
        [.. youtube.Requests.Select(request => QueryHelpers.ParseQuery(request.Query)["id"].ToString())];

    /// <summary>Roda <c>check-catalog</c>, que tem de dar certo, e devolve a frase dele.</summary>
    public static Task<string> CheckCatalogAsync(this JukerApiFactory factory) => factory.RunOkAsync("check-catalog");

    /// <summary>Adianta o relógio e roda as tarefas diárias, que não podem falhar.</summary>
    public static Task RunJobsAfterAsync(this JukerApiFactory factory, TimeSpan time)
    {
        factory.Time.Advance(time);
        return factory.RunDailyJobsAsync();
    }

    /// <summary>A música da playlist da casa com este código, como ela está agora.</summary>
    public static async Task<IReadOnlyDictionary<string, MediaItem>> HouseByCodeAsync(this JukerApiFactory factory, VenueInfo venue) =>
        (await factory.GetPlaylistAsync(venue)).ToDictionary(song => song.ExternalId, StringComparer.Ordinal);
}
