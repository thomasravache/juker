using Juker.Infrastructure;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.FindComandaBlock;

internal sealed class FindComandaBlockHandler(QueueDbContext db, VenueNight venueNight) : IQueryHandler<FindComandaBlockQuery, bool>
{
    public async Task<Result<bool>> Handle(FindComandaBlockQuery query, CancellationToken ct)
    {
        var night = (await venueNight.NowAsync(query.Venue, ct).ConfigureAwait(false)).Night;
        return Result<bool>.Success(await db.IsBlockedAsync(night, query.Comanda, ct).ConfigureAwait(false));
    }
}
