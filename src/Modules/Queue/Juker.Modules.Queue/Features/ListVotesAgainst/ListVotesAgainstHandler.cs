using System.Data;
using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.ListVotesAgainst;

internal sealed class ListVotesAgainstHandler(QueueDbContext db, VenueNight venueNight)
    : IQueryHandler<ListVotesAgainstQuery, IReadOnlyList<VotesAgainst>>
{
    private const int MaxVotedOut = 5;

    public async Task<Result<IReadOnlyList<VotesAgainst>>> Handle(ListVotesAgainstQuery query, CancellationToken ct)
    {
        var night = (await venueNight.NowAsync(query.Venue, ct).ConfigureAwait(false)).Night;

        // Todas as consultas leem o mesmo retrato do banco: o pedido que sai no meio não aparece em dois lugares nem some.
        var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var requests = db.Requests.AsNoTracking();
            var waiting = await requests.Waiting(night).WithScores(db).ToListAsync(ct).ConfigureAwait(false);
            var starts = await requests.FairStarts(night).ToListAsync(ct).ConfigureAwait(false);

            // FinishedAt parece sobrar, mas é a condição do índice por noite: sem ela, o banco lê a tabela inteira a cada consulta.
            var votedOut = await requests
                .Where(request => request.Night == night && request.FinishedAt != null)
                .Where(request => request.FinishReason == FinishReason.VotedOut)
                .OrderByDescending(request => request.FinishedAt)
                .ThenByDescending(request => request.Sequence)
                .Take(MaxVotedOut)
                .ToListAsync(ct)
                .ConfigureAwait(false);

            SongRequest[] shown = [.. WaitingLine.Sort(starts, waiting).Select(item => item.Request), .. votedOut];
            var ids = shown.Select(request => request.Id).ToArray();
            var against = (await db.Votes
                .Where(vote => vote.Value < 0 && ids.Contains(vote.RequestId))
                .OrderBy(vote => vote.Comanda)
                .Select(vote => new { vote.RequestId, vote.Comanda })
                .ToListAsync(ct)
                .ConfigureAwait(false)).ToLookup(vote => vote.RequestId, vote => vote.Comanda);

            return Result<IReadOnlyList<VotesAgainst>>.Success(
            [
                .. shown
                    .Where(request => against.Contains(request.Id))
                    .Select(request => new VotesAgainst(
                        request.Id, request.Title, request.Comanda!.Value, request.FinishReason is not null, [.. against[request.Id]])),
            ]);
        }
    }
}
