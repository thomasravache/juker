using Juker.Infrastructure;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Playback.Features.ConnectTv;
using Juker.Modules.Playback.Features.DisconnectTv;
using Juker.Modules.Playback.Features.FindTv;
using Juker.Modules.Playback.Features.GetStatus;
using Juker.Modules.Playback.Features.SetPaused;
using Juker.Modules.Playback.Features.SkipSong;
using Juker.SharedKernel;

namespace Juker.Modules.Playback;

/// <summary>
/// O <see cref="IPlaybackModule"/> das telas e do host. Quem recebe o bar o escolhe para a requisição; quem só tem o código
/// da TV não escolhe nenhum, e é a resposta que diz qual é.
/// </summary>
internal sealed class PlaybackFacade(
    TenantScope tenant,
    IQueryHandler<GetStatusQuery, PlayerStatus> getStatus,
    ICommandHandler<SetPausedCommand, bool> setPaused,
    ICommandHandler<SkipSongCommand, bool> skip,
    ICommandHandler<ConnectTvCommand, TvSession> connect,
    ICommandHandler<DisconnectTvCommand, bool> disconnect,
    IQueryHandler<FindTvQuery, TvIdentity?> findTv) : IPlaybackModule
{
    public async Task<PlayerStatus> GetStatusAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await getStatus.Handle(new GetStatusQuery(venue), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return setPaused.Handle(new SetPausedCommand(venue, paused), cancellationToken);
    }

    public Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return skip.Handle(new SkipSongCommand(venue, requestId), cancellationToken);
    }

    public async Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return (await connect.Handle(new ConnectTvCommand(venue), cancellationToken).ConfigureAwait(false)).Value;
    }

    public Task DisconnectTvAsync(VenueId venue, CancellationToken cancellationToken)
    {
        tenant.Use(venue);
        return disconnect.Handle(new DisconnectTvCommand(venue), cancellationToken);
    }

    public async Task<TvIdentity?> FindTvAsync(string token, CancellationToken cancellationToken) =>
        (await findTv.Handle(new FindTvQuery(token), cancellationToken).ConfigureAwait(false)).Value;
}
