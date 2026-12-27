using Juker.Infrastructure;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.CountSearchesLeft;

internal sealed class CountSearchesLeftHandler(IVenuesModule venues, ExternalResultsReader reader) : IQueryHandler<CountSearchesLeftQuery, int>
{
    public async Task<Result<int>> Handle(CountSearchesLeftQuery query, CancellationToken ct)
    {
        var rules = await venues.GetRulesAsync(query.Guest.Venue, ct).ConfigureAwait(false);
        return Result<int>.Success(await reader.CountLeftAsync(query.Guest, rules, ct).ConfigureAwait(false));
    }
}
