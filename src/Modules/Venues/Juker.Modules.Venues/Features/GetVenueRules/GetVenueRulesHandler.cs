using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.GetVenueRules;

internal sealed class GetVenueRulesHandler(VenuesDbContext db) : IQueryHandler<GetVenueRulesQuery, VenueRules>
{
    public async Task<Result<VenueRules>> Handle(GetVenueRulesQuery query, CancellationToken ct)
    {
        // Lida do banco a cada vez: o comando venue muda as regras a partir de outro processo.
        var venue = await db.Venues.AsNoTracking().SingleOrDefaultAsync(venue => venue.Id == query.Venue, ct).ConfigureAwait(false);
        return venue is null
            ? throw new InvalidOperationException($"O bar {query.Venue.Value} não existe.")
            : Result<VenueRules>.Success(venue.Rules);
    }
}
