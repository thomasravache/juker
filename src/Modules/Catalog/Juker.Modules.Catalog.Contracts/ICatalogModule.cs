using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Contracts;

/// <summary>Catálogo de músicas e playlist da casa.</summary>
public interface ICatalogModule
{
    /// <summary>Até 20 músicas que tocam neste bar. Texto com menos de 2 caracteres devolve vazio.</summary>
    /// <param name="venue">O bar que procura.</param>
    /// <param name="text">O texto como foi digitado.</param>
    /// <param name="karaokeOnly">Só as versões karaokê.</param>
    /// <param name="countMiss">
    /// Falso para o texto que ainda está sendo digitado: sem resultado, ele não vai para o log nem para
    /// <see cref="ListSearchMissesAsync"/>.
    /// </param>
    /// <param name="cancellationToken">Quando desistir.</param>
    Task<IReadOnlyList<MediaItem>> SearchAsync(
        VenueId venue, string text, bool karaokeOnly, bool countMiss, CancellationToken cancellationToken);

    /// <summary>Até 20 músicas da playlist da casa que o cliente deste bar pode pedir, na ordem do bar.</summary>
    /// <param name="venue">O bar que sugere.</param>
    /// <param name="karaokeOnly">Só as versões karaokê.</param>
    /// <param name="cancellationToken">Quando desistir.</param>
    Task<IReadOnlyList<MediaItem>> SuggestAsync(VenueId venue, bool karaokeOnly, CancellationToken cancellationToken);

    /// <summary>A música como este bar a vê. A que o cliente dele não pode pedir vem com <see cref="MediaItem.Playable"/> falso.</summary>
    Task<MediaItem?> FindAsync(VenueId venue, Guid mediaId, CancellationToken cancellationToken);

    /// <summary>A playlist da casa, na ordem do bar, só com o que toca.</summary>
    Task<IReadOnlyList<MediaItem>> GetHousePlaylistAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>O vídeo não toca mais em bar nenhum: sai da busca e das playlists da casa.</summary>
    Task MarkUnplayableAsync(Guid mediaId, CancellationToken cancellationToken);

    /// <summary>Veta (ou libera) a música neste bar. Importar de novo não desfaz o veto.</summary>
    Task SetBannedAsync(VenueId venue, Guid mediaId, bool banned, CancellationToken cancellationToken);

    /// <summary>
    /// As músicas vetadas neste bar, em ordem de título. Música de fora que a limpeza já apagou não aparece, e o veto dela
    /// continua.
    /// </summary>
    Task<IReadOnlyList<MediaItem>> ListBannedAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>A situação das músicas importadas, vista por este bar.</summary>
    Task<CatalogHealth> GetHealthAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>As músicas importadas que tocam neste bar: não vetadas e no ar. A que tem dois gêneros conta nos dois.</summary>
    Task<GenreCounts> CountByGenreAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>Os textos procurados naquela noite que não acharam nada, os mais buscados primeiro.</summary>
    Task<IReadOnlyList<SearchMiss>> ListSearchMissesAsync(VenueId venue, DateOnly night, int limit, CancellationToken cancellationToken);
}
