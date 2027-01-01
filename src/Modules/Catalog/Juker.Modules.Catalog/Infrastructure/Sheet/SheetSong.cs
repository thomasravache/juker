using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>Uma linha certa da planilha de músicas.</summary>
/// <param name="VideoId">O código de 11 caracteres do vídeo.</param>
/// <param name="House">Se a coluna <c>casa</c> diz <c>sim</c>.</param>
/// <param name="Genres">Os gêneros da coluna <c>genero</c>; nenhum se a célula está vazia ou se a planilha não tem a coluna.</param>
public sealed record SheetSong(
    string Title,
    string Artist,
    MediaKind Kind,
    string VideoId,
    TimeSpan Duration,
    bool House,
    Genres Genres = Genres.None);
