using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Features.AddByLink;
using Juker.Modules.Catalog.Features.CountSearchesLeft;
using Juker.Modules.Catalog.Features.FindOutsideSearch;
using Juker.Modules.Catalog.Features.MarkKaraoke;
using Juker.Modules.Catalog.Features.SearchOutside;
using Juker.Modules.Catalog.Features.SetExternalEnabled;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog;

/// <summary>
/// O <see cref="IExternalCatalog"/> das telas. Fica separado do <see cref="CatalogFacade"/>, que a Queue usa: este aqui é que
/// pergunta à Queue se a comanda está bloqueada (SPEC-0014, seção 4).
/// </summary>
internal sealed class ExternalCatalog(
    TenantScope tenant,
    ExternalSwitch externals,
    ICommandHandler<SetExternalEnabledCommand, bool> setEnabled,
    IQueryHandler<CountSearchesLeftQuery, int> countLeft,
    ICommandHandler<SearchOutsideCommand, ExternalResults> search,
    IQueryHandler<FindOutsideSearchQuery, ExternalResults?> find,
    ICommandHandler<MarkKaraokeCommand, bool> markKaraoke,
    ICommandHandler<AddByLinkCommand, MediaItem> addByLink) : IExternalCatalog
{
    public bool IsConfigured => externals.IsConfigured;

    public Task<bool> IsEnabledAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return externals.IsEnabledAsync(venue, cancellationToken);
    }

    public Task SetEnabledAsync(VenueId venue, bool enabled, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return setEnabled.Handle(new SetExternalEnabledCommand(venue, enabled), cancellationToken);
    }

    public async Task<int> CountSearchesLeftAsync(GuestIdentity guest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return (await countLeft.Handle(new CountSearchesLeftQuery(guest), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task<Result<ExternalResults>> SearchAsync(GuestIdentity guest, string text, bool karaoke, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        ArgumentNullException.ThrowIfNull(text);

        tenant.Use(guest.Venue);
        return search.Handle(new SearchOutsideCommand(guest, text, karaoke), cancellationToken);
    }

    public async Task<ExternalResults?> FindSearchAsync(GuestIdentity guest, Guid searchId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return (await find.Handle(new FindOutsideSearchQuery(guest, searchId), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task MarkKaraokeAsync(GuestIdentity guest, Guid mediaId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);

        tenant.Use(guest.Venue);
        return markKaraoke.Handle(new MarkKaraokeCommand(guest, mediaId), cancellationToken);
    }

    public Task<Result<MediaItem>> AddByLinkAsync(GuestIdentity guest, string link, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(guest);
        ArgumentNullException.ThrowIfNull(link);

        tenant.Use(guest.Venue);
        return addByLink.Handle(new AddByLinkCommand(guest, link), cancellationToken);
    }
}
