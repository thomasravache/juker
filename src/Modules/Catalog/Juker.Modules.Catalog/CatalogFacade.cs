using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Features.CountByGenre;
using Juker.Modules.Catalog.Features.FindSong;
using Juker.Modules.Catalog.Features.GetHealth;
using Juker.Modules.Catalog.Features.GetHousePlaylist;
using Juker.Modules.Catalog.Features.ListBanned;
using Juker.Modules.Catalog.Features.ListSearchMisses;
using Juker.Modules.Catalog.Features.MarkUnplayable;
using Juker.Modules.Catalog.Features.SearchSongs;
using Juker.Modules.Catalog.Features.SetBanned;
using Juker.Modules.Catalog.Features.SuggestSongs;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog;

/// <summary>
/// O <see cref="ICatalogModule"/> das telas e dos outros módulos. Escolhe o bar da requisição, menos ao tirar uma música do
/// ar, que vale para todos.
/// </summary>
internal sealed class CatalogFacade(
    TenantScope tenant,
    IQueryHandler<SearchSongsQuery, IReadOnlyList<MediaItem>> search,
    IQueryHandler<SuggestSongsQuery, IReadOnlyList<MediaItem>> suggest,
    IQueryHandler<FindSongQuery, MediaItem?> find,
    IQueryHandler<GetHousePlaylistQuery, IReadOnlyList<MediaItem>> getHousePlaylist,
    ICommandHandler<MarkUnplayableCommand, bool> markUnplayable,
    ICommandHandler<SetBannedCommand, bool> setBanned,
    IQueryHandler<ListBannedQuery, IReadOnlyList<MediaItem>> listBanned,
    IQueryHandler<GetHealthQuery, CatalogHealth> getHealth,
    IQueryHandler<CountByGenreQuery, GenreCounts> countByGenre,
    IQueryHandler<ListSearchMissesQuery, IReadOnlyList<SearchMiss>> listMisses) : ICatalogModule
{
    public async Task<IReadOnlyList<MediaItem>> SearchAsync(
        VenueId venue, string text, bool karaokeOnly, bool countMiss, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);

        tenant.Use(venue);
        return (await search.Handle(new SearchSongsQuery(venue, text, karaokeOnly, countMiss), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<IReadOnlyList<MediaItem>> SuggestAsync(VenueId venue, bool karaokeOnly, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await suggest.Handle(new SuggestSongsQuery(venue, karaokeOnly), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<MediaItem?> FindAsync(VenueId venue, Guid mediaId, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await find.Handle(new FindSongQuery(venue, mediaId), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<IReadOnlyList<MediaItem>> GetHousePlaylistAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await getHousePlaylist.Handle(new GetHousePlaylistQuery(), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task MarkUnplayableAsync(Guid mediaId, CancellationToken cancellationToken) =>
        markUnplayable.Handle(new MarkUnplayableCommand(mediaId), cancellationToken);

    public Task SetBannedAsync(VenueId venue, Guid mediaId, bool banned, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return setBanned.Handle(new SetBannedCommand(venue, mediaId, banned), cancellationToken);
    }

    public async Task<IReadOnlyList<MediaItem>> ListBannedAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await listBanned.Handle(new ListBannedQuery(), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<CatalogHealth> GetHealthAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await getHealth.Handle(new GetHealthQuery(), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<GenreCounts> CountByGenreAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await countByGenre.Handle(new CountByGenreQuery(), cancellationToken).ConfigureAwait(false)).Value;
    }

    public async Task<IReadOnlyList<SearchMiss>> ListSearchMissesAsync(
        VenueId venue, DateOnly night, int limit, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await listMisses.Handle(new ListSearchMissesQuery(night, limit), cancellationToken).ConfigureAwait(false)).Value;
    }
}
