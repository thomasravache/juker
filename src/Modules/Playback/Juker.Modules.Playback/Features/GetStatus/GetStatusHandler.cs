using Juker.Infrastructure;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Playback.Infrastructure;
using Juker.Modules.Playback.Infrastructure.Persistence;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Playback.Features.GetStatus;

internal sealed class GetStatusHandler(PlaybackDbContext db, PlayerTurn turn, IQueueModule queue)
    : IQueryHandler<GetStatusQuery, PlayerStatus>
{
    public async Task<Result<PlayerStatus>> Handle(GetStatusQuery query, CancellationToken ct)
    {
        var player = await db.Players.AsNoTracking().SingleOrDefaultAsync(ct).ConfigureAwait(false);
        var playing = (await queue.GetAsync(query.Venue, ct).ConfigureAwait(false)).Now;
        var (rules, now) = await turn.NowAsync(query.Venue, ct).ConfigureAwait(false);
        return Result<PlayerStatus>.Success(
            PlayerView.StatusOf(player?.ToState() ?? new PlayerState(), now < player?.ExpiresAt, playing, rules, now));
    }
}
