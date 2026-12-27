using Juker.Infrastructure;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.ListVotes;

internal sealed class ListVotesHandler(QueueDbContext db, VenueNight venueNight)
    : IQueryHandler<ListVotesQuery, IReadOnlyDictionary<Guid, int>>
{
    public async Task<Result<IReadOnlyDictionary<Guid, int>>> Handle(ListVotesQuery query, CancellationToken ct)
    {
        var night = (await venueNight.NowAsync(query.Guest.Venue, ct).ConfigureAwait(false)).Night;
        return Result<IReadOnlyDictionary<Guid, int>>.Success(await db.VotesInWaiting(night, query.Guest.Comanda)
            .AsNoTracking()
            .ToDictionaryAsync(vote => vote.RequestId, vote => vote.Value, ct)
            .ConfigureAwait(false));
    }
}
