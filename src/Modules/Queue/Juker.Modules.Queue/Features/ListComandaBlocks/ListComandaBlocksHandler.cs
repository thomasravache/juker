using Juker.Infrastructure;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.ListComandaBlocks;

internal sealed class ListComandaBlocksHandler(QueueDbContext db, VenueNight venueNight)
    : IQueryHandler<ListComandaBlocksQuery, IReadOnlyList<int>>
{
    public async Task<Result<IReadOnlyList<int>>> Handle(ListComandaBlocksQuery query, CancellationToken ct)
    {
        var night = (await venueNight.NowAsync(query.Venue, ct).ConfigureAwait(false)).Night;
        return Result<IReadOnlyList<int>>.Success(await db.Blocks
            .Where(block => block.Night == night)
            .Select(block => block.Comanda)
            .OrderBy(comanda => comanda)
            .ToListAsync(ct)
            .ConfigureAwait(false));
    }
}
