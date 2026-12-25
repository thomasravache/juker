using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Infrastructure.Sheet;

/// <summary>Uma linha certa da planilha de músicas.</summary>
/// <param name="VideoId">O código de 11 caracteres do vídeo.</param>
/// <param name="House">Se a coluna <c>casa</c> diz <c>sim</c>.</param>
public sealed record SheetSong(string Title, string Artist, MediaKind Kind, string VideoId, TimeSpan Duration, bool House);
