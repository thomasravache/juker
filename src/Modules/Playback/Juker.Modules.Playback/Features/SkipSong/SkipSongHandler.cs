using Juker.Infrastructure;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Playback.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.SkipSong;

internal sealed class SkipSongHandler(PlayerTurn turn, IQueueModule queue, SongChanges changes) : ICommandHandler<SkipSongCommand, bool>
{
    public Task<Result<bool>> Handle(SkipSongCommand command, CancellationToken ct) => turn.RunAsync(
        command.Venue,
        async (player, moment, ct) =>
        {
            var playing = (await queue.GetAsync(command.Venue, ct).ConfigureAwait(false)).Now;
            if (playing?.RequestId != command.RequestId)
            {
                return Result<bool>.Success(false);
            }

            var state = player.ToState();
            var decision = PlayerRule.Skip(state, moment.Now);
            await changes.ApplyAsync(command.Venue, playing, state, decision, ct).ConfigureAwait(false);
            player.Keep(decision.State);
            return Result<bool>.Success(true);
        },
        ct);
}
