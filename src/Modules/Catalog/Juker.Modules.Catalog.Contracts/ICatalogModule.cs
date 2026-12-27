#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0038): GetHealthAsync lança NotImplementedException até a implementação
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Contracts;

/// <summary>Catálogo de músicas e playlist da casa.</summary>
public interface ICatalogModule
{
    /// <summary>Até 20 músicas que tocam neste bar. Texto com menos de 2 caracteres devolve vazio.</summary>
    Task<IReadOnlyList<MediaItem>> SearchAsync(VenueId venue, string text, bool karaokeOnly, CancellationToken cancellationToken);

    Task<MediaItem?> FindAsync(VenueId venue, Guid mediaId, CancellationToken cancellationToken);

    /// <summary>A playlist da casa, na ordem do bar, só com o que toca.</summary>
    Task<IReadOnlyList<MediaItem>> GetHousePlaylistAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>O vídeo não toca mais em bar nenhum: sai da busca e das playlists da casa.</summary>
    Task MarkUnplayableAsync(Guid mediaId, CancellationToken cancellationToken);

    /// <summary>Veta (ou libera) a música neste bar. Importar de novo não desfaz o veto.</summary>
    Task SetBannedAsync(VenueId venue, Guid mediaId, bool banned, CancellationToken cancellationToken);

    /// <summary>A situação das músicas importadas, vista por este bar.</summary>
    /// <remarks>O corpo é só do esqueleto (SPEC-0038): sai na implementação, e aí toda classe da interface tem o seu.</remarks>
    Task<CatalogHealth> GetHealthAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();
}
