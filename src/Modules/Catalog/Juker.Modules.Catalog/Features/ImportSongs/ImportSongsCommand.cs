using Juker.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Sheet;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.ImportSongs;

/// <summary>Grava as músicas de uma planilha, tudo ou nada.</summary>
/// <param name="Songs">As músicas, na ordem do arquivo, sem vídeo repetido.</param>
/// <param name="Venue">O bar dono da playlist da casa, ou nulo para não mexer em nenhuma.</param>
/// <param name="HasGenres">Se a planilha diz o gênero das músicas. Sem ele, cada uma fica com o que tinha.</param>
internal sealed record ImportSongsCommand(IReadOnlyList<SheetSong> Songs, VenueId? Venue, bool HasGenres) : ICommand<ImportedSongs>;
