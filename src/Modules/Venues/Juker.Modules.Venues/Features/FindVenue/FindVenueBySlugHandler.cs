using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.FindVenue;

internal sealed class FindVenueBySlugHandler(VenuesDbContext db) : IQueryHandler<FindVenueBySlugQuery, VenueInfo?>
{
    public async Task<Result<VenueInfo?>> Handle(FindVenueBySlugQuery query, CancellationToken ct)
    {
        var slug = query.Slug.ToLowerInvariant();
        return Result<VenueInfo?>.Success(await db.Venues
            .Where(venue => venue.Slug == slug)
            .Select(venue => new VenueInfo(venue.Id, venue.Slug, venue.Name))
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false));
    }
}
