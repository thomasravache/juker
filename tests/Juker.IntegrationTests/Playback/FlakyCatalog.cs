using Juker.Fakes;
using Juker.Modules.Catalog.Contracts;
using Juker.SharedKernel;

namespace Juker.IntegrationTests.Playback;

/// <summary>O <see cref="FakeCatalog"/>, que não consegue tirar uma música quando o teste pede.</summary>
internal sealed class FlakyCatalog(FakeCatalog catalog) : ICatalogModule
{
    private int _failingMarks;

    /// <summary>O catálogo de dentro, para o teste pôr as músicas.</summary>
    public FakeCatalog Inner => catalog;

    public void FailNextMark() => Interlocked.Increment(ref _failingMarks);

    public Task<IReadOnlyList<MediaItem>> SearchAsync(
        VenueId venue, string text, bool karaokeOnly, bool countMiss, CancellationToken cancellationToken) =>
        catalog.SearchAsync(venue, text, karaokeOnly, countMiss, cancellationToken);

    public Task<IReadOnlyList<MediaItem>> SuggestAsync(VenueId venue, bool karaokeOnly, CancellationToken cancellationToken) =>
        catalog.SuggestAsync(venue, karaokeOnly, cancellationToken);

    public Task<MediaItem?> FindAsync(VenueId venue, Guid mediaId, CancellationToken cancellationToken) =>
        catalog.FindAsync(venue, mediaId, cancellationToken);

    public Task<IReadOnlyList<MediaItem>> GetHousePlaylistAsync(VenueId venue, CancellationToken cancellationToken) =>
        catalog.GetHousePlaylistAsync(venue, cancellationToken);

    public Task MarkUnplayableAsync(Guid mediaId, CancellationToken cancellationToken) =>
        Interlocked.Exchange(ref _failingMarks, 0) > 0
            ? throw new InvalidOperationException("Falha pedida pelo teste.")
            : catalog.MarkUnplayableAsync(mediaId, cancellationToken);

    public Task SetBannedAsync(VenueId venue, Guid mediaId, bool banned, CancellationToken cancellationToken) =>
        catalog.SetBannedAsync(venue, mediaId, banned, cancellationToken);

    public Task<IReadOnlyList<MediaItem>> ListBannedAsync(VenueId venue, CancellationToken cancellationToken) =>
        catalog.ListBannedAsync(venue, cancellationToken);

    public Task<CatalogHealth> GetHealthAsync(VenueId venue, CancellationToken cancellationToken) => catalog.GetHealthAsync(venue, cancellationToken);

    public Task<GenreCounts> CountByGenreAsync(VenueId venue, CancellationToken cancellationToken) =>
        catalog.CountByGenreAsync(venue, cancellationToken);

    public Task<IReadOnlyList<SearchMiss>> ListSearchMissesAsync(
        VenueId venue, DateOnly night, int limit, CancellationToken cancellationToken) =>
        catalog.ListSearchMissesAsync(venue, night, limit, cancellationToken);
}
