using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.GetTerms;

internal sealed class GetTermsHandler(VenuesDbContext db) : IQueryHandler<GetTermsQuery, VenueTerms>
{
    public async Task<Result<VenueTerms>> Handle(GetTermsQuery query, CancellationToken ct)
    {
        var accepted = await db.TermsAcceptances.AsNoTracking()
            .SingleOrDefaultAsync(acceptance => acceptance.Version == VenueTerms.CurrentVersion, ct)
            .ConfigureAwait(false);
        return Result<VenueTerms>.Success(new VenueTerms(VenueTerms.CurrentVersion, accepted?.AcceptedBy, accepted?.AcceptedAt));
    }
}
