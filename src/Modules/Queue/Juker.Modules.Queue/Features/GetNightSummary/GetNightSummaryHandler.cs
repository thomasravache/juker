using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.GetNightSummary;

internal sealed class GetNightSummaryHandler(QueueDbContext db, VenueNight venueNight) : IQueryHandler<GetNightSummaryQuery, NightSummary>
{
    private const int MaxTopSongs = 10;

    public async Task<Result<NightSummary>> Handle(GetNightSummaryQuery query, CancellationToken ct)
    {
        var moment = await venueNight.NowAsync(query.Venue, ct).ConfigureAwait(false);
        var first = SummaryNights.FirstNight(moment.Rules, moment.Now);
        var night = query.Night ?? SummaryNights.OpeningNight(moment.Rules, moment.Now);

        // A noite inteira de uma vez, que são centenas de linhas: todas as contas saem do mesmo retrato do banco. Fora da faixa
        // não há o que contar, mesmo que a limpeza diária ainda não tenha passado.
        List<SongRequest> all = night < first || night > moment.Night
            ? []
            : await db.Requests
                .AsNoTracking()
                .Where(request => request.Night == night)
                .OrderBy(request => request.Sequence)
                .ToListAsync(ct)
                .ConfigureAwait(false);

        var requests = all.Where(request => request.Comanda is not null).ToList();
        PlayedSong[] songs =
        [
            .. all
                .Where(request => request.StartedAt is not null)
                .OrderBy(request => request.StartOrder)
                .Select(request => new PlayedSong(request.StartedAt!.Value, request.FinishedAt, request.FinishReason, request.Duration)),
        ];
        var silence = NightSound.SilenceOf(songs);
        return Result<NightSummary>.Success(new NightSummary
        {
            Night = night,
            FirstNight = first,
            LastNight = moment.Night,
            ComandasRequesting = requests.Select(request => request.Comanda).Distinct().Count(),
            Requests = requests.Count,
            Played = requests.Count(request => request.FinishReason == FinishReason.Played),
            Skipped = requests.Count(request => request.FinishReason == FinishReason.Skipped),
            RemovedByVenue = requests.Count(request => request is { FinishReason: FinishReason.Removed, RemovedByGuest: false }),
            Failed = requests.Count(request => request.FinishReason == FinishReason.Failed),
            HouseSongs = all.Count(request => request is { Comanda: null, FinishReason: FinishReason.Played or FinishReason.Skipped }),
            LongestSilence = silence.Longest,
            TotalSilence = silence.Total,
            StalledTime = NightSound.StalledTimeOf(songs, moment.Rules),
            TopSongs = TopSongsOf(requests),
        });
    }

    // Os pedidos vêm na ordem em que foram feitos, e a ordenação não troca a ordem de quem empata: fica antes a pedida primeiro.
    private static RequestedSong[] TopSongsOf(List<SongRequest> requests) =>
    [
        .. requests
            .GroupBy(request => request.MediaId)
            .Select(song => (Newest: song.Last(), Times: song.Count()))
            .OrderByDescending(song => song.Times)
            .Take(MaxTopSongs)
            .Select(song => new RequestedSong(song.Newest.Title, song.Newest.Artist, song.Times)),
    ];
}
