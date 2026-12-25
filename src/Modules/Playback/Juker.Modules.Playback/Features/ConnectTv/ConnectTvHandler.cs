using Juker.Infrastructure;
using Juker.Infrastructure.Security;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Playback.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.ConnectTv;

internal sealed class ConnectTvHandler(PlayerTurn turn) : ICommandHandler<ConnectTvCommand, TvSession>
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(365);

    public Task<Result<TvSession>> Handle(ConnectTvCommand command, CancellationToken ct) => turn.RunAsync(
        command.Venue,
        (player, moment, _) =>
        {
            var session = new TvSession(new TvIdentity(command.Venue), SessionToken.Create(), moment.Now + SessionLifetime);
            player.Connect(SessionToken.Hash(session.Token), session.ExpiresAt);
            player.Keep(PlayerRule.ChangeTv(player.ToState(), moment.Now));
            return Task.FromResult(Result<TvSession>.Success(session));
        },
        ct);
}
