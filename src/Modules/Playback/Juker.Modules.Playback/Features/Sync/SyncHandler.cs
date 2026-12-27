using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Playback.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.Sync;

internal sealed class SyncHandler(
    PlayerTurn turn, SongChanges changes, IQueueModule queue, IVenuesModule venues, ISessionsModule sessions, ICatalogModule catalog)
    : ICommandHandler<SyncCommand, SyncReply>
{
    private const int MaxNext = 3;
    private const int MaxReserve = 10;

    public async Task<Result<SyncReply>> Handle(SyncCommand command, CancellationToken ct)
    {
        var venue = command.Venue;
        var (state, snapshot, now) = await turn
            .RunAsync(venue, (player, moment, ct) => BeatAsync(command, player, moment, ct), ct)
            .ConfigureAwait(false);

        // Sem a vez do bar: o resto da resposta só lê.
        var page = new VenuePage(command.Site, await venues.GetAsync(venue, ct).ConfigureAwait(false));
        var pin = await sessions.GetPinAsync(venue, ct).ConfigureAwait(false);
        var playlist = await catalog.GetHousePlaylistAsync(venue, ct).ConfigureAwait(false);
        return Result<SyncReply>.Success(new SyncReply
        {
            Venue = page.Venue.Name,
            Now = snapshot.Now is { } playing ? ToCurrent(playing, PlayerView.StartAt(state, playing)) : null,
            Next =
            [
                .. snapshot.Next.Take(MaxNext)
                    .Select(item => new SyncReply.NextSong(item.Media.Title, item.Media.Artist, item.Comanda, item.Score)),
            ],
            Paused = state.PausedAt is not null,
            Accepting = snapshot.AcceptingRequests,
            RetryIn = PlayerView.RetryIn(state, snapshot.Now, now),
            Code = pin.Code,
            Address = page.Address,
            QrUrl = $"{TvEndpoints.QrPath}?v={VenuePage.QrVersion(pin)}",
            Reserve =
            [
                .. playlist.Take(MaxReserve)
                    .Select(media => new SyncReply.ReserveSong(media.Provider, media.ExternalId, media.Title, media.Artist)),
            ],
            Version = ProgramVersion.Current,
        });
    }

    private async Task<(PlayerState State, QueueSnapshot Queue, DateTimeOffset Now)> BeatAsync(
        SyncCommand command, Player player, PlayerMoment moment, CancellationToken ct)
    {
        var snapshot = await queue.GetAsync(command.Venue, ct).ConfigureAwait(false);
        var before = player.ToState();
        var decision = PlayerRule.Decide(command.Beat, snapshot.Now, before, moment.Rules, moment.Now);
        if (await changes.ApplyAsync(command.Venue, snapshot.Now, before, decision, ct).ConfigureAwait(false))
        {
            snapshot = await queue.GetAsync(command.Venue, ct).ConfigureAwait(false);
        }

        player.Keep(decision.State);
        return (decision.State, snapshot, moment.Now);
    }

    private static SyncReply.CurrentSong ToCurrent(QueueItem playing, TimeSpan startAt) => new(
        playing.RequestId,
        playing.Media.Provider,
        playing.Media.ExternalId,
        playing.Media.Title,
        playing.Media.Artist,
        playing.Media.Kind,
        playing.Comanda,
        startAt.TotalSeconds);
}
