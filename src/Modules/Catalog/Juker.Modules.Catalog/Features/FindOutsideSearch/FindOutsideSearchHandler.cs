using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.FindOutsideSearch;

internal sealed class FindOutsideSearchHandler(
    CatalogDbContext db, ExternalSwitch externals, IVenuesModule venues, ExternalResultsReader reader, TimeProvider time)
    : IQueryHandler<FindOutsideSearchQuery, ExternalResults?>
{
    public async Task<Result<ExternalResults?>> Handle(FindOutsideSearchQuery query, CancellationToken ct)
    {
        var guest = query.Guest;
        var rules = await venues.GetRulesAsync(guest.Venue, ct).ConfigureAwait(false);
        if (guest.Night != rules.NightOf(time.GetUtcNow()) || !await externals.IsEnabledAsync(guest.Venue, ct).ConfigureAwait(false))
        {
            return Result<ExternalResults?>.Success(null);
        }

        var search = await db.ExternalSearches
            .AsNoTracking()
            .Of(guest)
            .SingleOrDefaultAsync(search => search.Id == query.SearchId && search.MediaIds != null, ct)
            .ConfigureAwait(false);
        return Result<ExternalResults?>.Success(
            search is null ? null : await reader.ReadAsync(search, guest, rules, ct).ConfigureAwait(false));
    }
}
