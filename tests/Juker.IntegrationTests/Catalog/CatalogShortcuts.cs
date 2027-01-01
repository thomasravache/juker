using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O módulo Catalog como ele é usado: o comando pelo executor e a interface num escopo por chamada.</summary>
internal static class CatalogShortcuts
{
    public const string Header = "titulo;artista;tipo;youtube;duracao;casa";

    /// <summary>O CSV de exemplo da SPEC-0015: cinco músicas, três delas da casa.</summary>
    public const string Example =
        $""""
        {Header}
        Evidências;Chitãozinho & Xororó;clipe;https://www.youtube.com/watch?v=abcDEF123_-;4:38;sim
        Evidências (Karaokê);Canal do Karaokê;karaoke;kar4OKEvid0;4:41;
        "Doce Menina; ao vivo";"Trio ""Boa Praça""";ao-vivo;https://youtu.be/doceMenina1;5:56;sim
        Back In Black;AC/DC;clipe;backINblack;4:15;
        Tempo Perdido;Legião Urbana;letra;https://www.youtube.com/shorts/tempoPerd1d;5:02;sim

        """";

    /// <summary>Uma planilha com o cabeçalho e estas linhas.</summary>
    public static string Sheet(params string[] lines) => string.Join('\n', [Header, .. lines]);

    /// <summary>O Bar do Samba, que aceita vídeo de até 12 minutos.</summary>
    public static async Task<VenueInfo> CreateSambaAsync(this JukerApiFactory factory)
    {
        await factory.RunOkAsync(
            "venue", "--slug", "samba", "--name", "Bar do Samba", "--comandas", "1-300", "--max-minutes", "12");
        return (await factory.FindVenueAsync("samba"))!;
    }

    /// <summary>Importa a planilha pela entrada do comando, que tem de dar certo, e devolve o que ele mostrou.</summary>
    public static async Task<string> ImportAsync(this JukerApiFactory factory, string sheet, string? venue = null)
    {
        var result = await factory.RunAdminAsync(ImportArguments(venue), sheet);
        result.ExitCode.Should().Be(0, "a importação tem de dar certo. Erros:\n{0}", result.Error);
        result.Error.Should().BeEmpty();
        return result.Output.TrimEnd();
    }

    /// <summary>Importa pela entrada uma planilha que tem de ser recusada e devolve o texto do erro.</summary>
    public static async Task<string> ImportRefusedAsync(this JukerApiFactory factory, string sheet, string? venue = null)
    {
        var result = await factory.RunAdminAsync(ImportArguments(venue), sheet);
        result.ExitCode.Should().Be(1, "a importação tem de ser recusada");
        result.Output.Should().BeEmpty();
        return result.Error.TrimEnd();
    }

    public static Task<IReadOnlyList<MediaItem>> SearchAsync(
        this JukerApiFactory factory, VenueInfo venue, string text, bool karaokeOnly = false, bool countMiss = true) =>
        factory.CallAsync((catalog, ct) => catalog.SearchAsync(venue.Id, text, karaokeOnly, countMiss, ct));

    /// <summary>Os títulos que a busca traz, na ordem dela.</summary>
    public static async Task<IEnumerable<string>> SearchTitlesAsync(
        this JukerApiFactory factory, VenueInfo venue, string text, bool karaokeOnly = false) =>
        (await factory.SearchAsync(venue, text, karaokeOnly)).Select(song => song.Title);

    /// <summary>A música com este título, entre as que a busca por ele traz.</summary>
    public static async Task<MediaItem> SearchByTitleAsync(this JukerApiFactory factory, VenueInfo venue, string title) =>
        (await factory.SearchAsync(venue, title)).Should()
            .ContainSingle(song => string.Equals(song.Title, title, StringComparison.Ordinal)).Subject;

    public static Task<MediaItem?> FindSongAsync(this JukerApiFactory factory, VenueInfo venue, Guid mediaId) =>
        factory.CallAsync((catalog, ct) => catalog.FindAsync(venue.Id, mediaId, ct));

    public static Task<IReadOnlyList<MediaItem>> GetPlaylistAsync(this JukerApiFactory factory, VenueInfo venue) =>
        factory.CallAsync((catalog, ct) => catalog.GetHousePlaylistAsync(venue.Id, ct));

    /// <summary>Os títulos da playlist da casa, na ordem dela.</summary>
    public static async Task<IEnumerable<string>> PlaylistTitlesAsync(this JukerApiFactory factory, VenueInfo venue) =>
        (await factory.GetPlaylistAsync(venue)).Select(song => song.Title);

    /// <summary>Os títulos que o bar sugere ao cliente, na ordem dele.</summary>
    public static async Task<IEnumerable<string>> SuggestTitlesAsync(this JukerApiFactory factory, VenueInfo venue, bool karaokeOnly = false) =>
        (await factory.CallAsync((catalog, ct) => catalog.SuggestAsync(venue.Id, karaokeOnly, ct))).Select(song => song.Title);

    public static Task MarkUnplayableAsync(this JukerApiFactory factory, Guid mediaId) =>
        factory.CallAsync(async (catalog, ct) =>
        {
            await catalog.MarkUnplayableAsync(mediaId, ct);
            return true;
        });

    public static Task SetBannedAsync(this JukerApiFactory factory, VenueInfo venue, Guid mediaId, bool banned) =>
        factory.CallAsync(async (catalog, ct) =>
        {
            await catalog.SetBannedAsync(venue.Id, mediaId, banned, ct);
            return true;
        });

    public static Task<CatalogHealth> GetHealthAsync(this JukerApiFactory factory, VenueInfo venue) =>
        factory.CallAsync((catalog, ct) => catalog.GetHealthAsync(venue.Id, ct));

    public static Task<GenreCounts> CountByGenreAsync(this JukerApiFactory factory, VenueInfo venue) =>
        factory.CallAsync((catalog, ct) => catalog.CountByGenreAsync(venue.Id, ct));

    /// <summary>O que o bar procurou e não achou nesta noite, até o limite da página.</summary>
    public static Task<IReadOnlyList<SearchMiss>> ListSearchMissesAsync(
        this JukerApiFactory factory, VenueInfo venue, DateOnly night, int limit = 10) =>
        factory.CallAsync((catalog, ct) => catalog.ListSearchMissesAsync(venue.Id, night, limit, ct));

    /// <summary>O banco inteiro como texto, em ordem, para provar que nada mudou.</summary>
    public static async Task<IReadOnlyList<string>> ReadDatabaseAsync(this JukerApiFactory factory) =>
        [.. (await DatabaseRows.ReadAsync(factory)).Select(row => $"{row.Table} {row.Text}").Order(StringComparer.Ordinal)];

    private static string[] ImportArguments(string? venue) =>
        venue is null ? ["import-catalog", "--file", "-"] : ["import-catalog", "--file", "-", "--venue", venue];

    // Um escopo por chamada: cada um atende um bar só.
    private static async Task<T> CallAsync<T>(this JukerApiFactory factory, Func<ICatalogModule, CancellationToken, Task<T>> call)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<ICatalogModule>(), TestContext.Current.CancellationToken);
    }
}
