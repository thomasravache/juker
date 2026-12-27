using Juker.Infrastructure;
using Juker.Modules.Playback.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.DisconnectTv;

internal sealed class DisconnectTvHandler(PlayerTurn turn) : ICommandHandler<DisconnectTvCommand, bool>
{
    public Task<Result<bool>> Handle(DisconnectTvCommand command, CancellationToken ct) => turn.RunAsync(
        command.Venue,
        (player, _, _) =>
        {
            var wasConnected = player.TokenHash is not null;
            player.Disconnect();
            return Task.FromResult(Result<bool>.Success(wasConnected));
        },
        ct);
}
