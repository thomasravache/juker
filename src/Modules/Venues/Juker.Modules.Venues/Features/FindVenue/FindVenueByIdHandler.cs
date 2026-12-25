using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.FindVenue;

internal sealed class FindVenueByIdHandler(VenuesDbContext db) : IQueryHandler<FindVenueByIdQuery, VenueInfo?>
{
    public async Task<Result<VenueInfo?>> Handle(FindVenueByIdQuery query, CancellationToken ct) =>
        Result<VenueInfo?>.Success(await db.Venues
            .Where(venue => venue.Id == query.Venue)
            .Select(venue => new VenueInfo(venue.Id, venue.Slug, venue.Name))
            .SingleOrDefaultAsync(ct)
            .ConfigureAwait(false));
}
