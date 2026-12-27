using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.StartNext;

internal sealed class StartNextHandler(QueueDbContext db, VenueNight venueNight, ICatalogModule catalog, IIdGenerator ids)
    : ICommandHandler<StartNextCommand, QueueItem?>
{
    public async Task<Result<QueueItem?>> Handle(StartNextCommand command, CancellationToken ct)
    {
        // Antes da vez: enquanto o catálogo responde, ninguém espera.
        var playlist = await catalog.GetHousePlaylistAsync(command.Venue, ct).ConfigureAwait(false);
        var playing = await venueNight
            .InTurnAsync(command.Venue, moment => StartAsync(command, playlist, moment, ct), ct)
            .ConfigureAwait(false);
        return Result<QueueItem?>.Success(playing?.Request.ToPlayingItem(playing.Score));
    }

    private async Task<ScoredRequest?> StartAsync(
        StartNextCommand command, IReadOnlyList<MediaItem> playlist, NightMoment moment, CancellationToken ct)
    {
        if (await db.Requests.Playing().WithScores(db).SingleOrDefaultAsync(ct).ConfigureAwait(false) is { } playing)
        {
            return playing;
        }

        var next = command.HouseFirst
            ? await FromHouseAsync().ConfigureAwait(false) ?? await FirstWaitingAsync(moment.Night, ct).ConfigureAwait(false)
            : await FirstWaitingAsync(moment.Night, ct).ConfigureAwait(false) ?? await FromHouseAsync().ConfigureAwait(false);
        next?.Request.Start(moment, await db.NextStartOrderAsync(ct).ConfigureAwait(false));
        return next;

        async Task<ScoredRequest?> FromHouseAsync()
        {
            if (await LeastRecentAsync(playlist, ct).ConfigureAwait(false) is not { } media)
            {
                return null;
            }

            var request = SongRequest.FromHouse(ids.NewId(), command.Venue, media, moment);
            db.Requests.Add(request);
            return new ScoredRequest(request, Score: 0);
        }
    }

    private async Task<ScoredRequest?> FirstWaitingAsync(DateOnly night, CancellationToken ct)
    {
        var waiting = await db.Requests.Waiting(night).WithScores(db).ToListAsync(ct).ConfigureAwait(false);
        var starts = await db.Requests.FairStarts(night).ToListAsync(ct).ConfigureAwait(false);
        return WaitingLine.Sort(starts, waiting) is [var first, ..] ? first : null;
    }

    // A da casa que está há mais tempo sem começar neste bar, contando os começos de comanda. A que nunca começou vem antes, e o
    // MinBy fica com a primeira da playlist quando empata.
    private async Task<MediaItem?> LeastRecentAsync(IReadOnlyList<MediaItem> playlist, CancellationToken ct)
    {
        if (playlist.Count == 0)
        {
            return null;
        }

        var lastStarts = await db.Requests
            .Where(request => request.StartOrder != null)
            .GroupBy(request => request.MediaId)
            .Select(starts => new { MediaId = starts.Key, Last = starts.Max(start => start.StartOrder!.Value) })
            .ToDictionaryAsync(start => start.MediaId, start => start.Last, ct)
            .ConfigureAwait(false);
        return playlist.MinBy(media => lastStarts.GetValueOrDefault(media.MediaId));
    }
}
