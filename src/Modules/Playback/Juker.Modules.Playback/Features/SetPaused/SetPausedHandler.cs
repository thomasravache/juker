using Juker.Infrastructure;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Playback.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.SetPaused;

internal sealed class SetPausedHandler(PlayerTurn turn) : ICommandHandler<SetPausedCommand, bool>
{
    public Task<Result<bool>> Handle(SetPausedCommand command, CancellationToken ct) => turn.RunAsync(
        command.Venue,
        (player, moment, _) =>
        {
            player.Keep(PlayerRule.SetPaused(player.ToState(), command.Paused, moment.Rules, moment.Now));
            return Task.FromResult(Result<bool>.Success(command.Paused));
        },
        ct);
}
