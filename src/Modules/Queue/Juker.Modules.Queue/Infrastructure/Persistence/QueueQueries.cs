using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Infrastructure.Persistence;

internal static class QueueQueries
{
    /// <summary>A que toca, que é uma só, mesmo que venha de uma noite anterior.</summary>
    public static IQueryable<SongRequest> Playing(this IQueryable<SongRequest> requests) =>
        requests.Where(request => request.StartedAt != null && request.FinishedAt == null);

    /// <summary>Os pedidos que esperam nesta noite, na ordem em que foram gravados.</summary>
    public static IQueryable<SongRequest> Waiting(this IQueryable<SongRequest> requests, DateOnly night) => requests
        .Where(request => request.StartedAt == null && request.FinishedAt == null && request.Night == night)
        .OrderBy(request => request.Sequence);

    /// <summary>Cada pedido com o saldo de votos dele, na mesma consulta e na mesma ordem.</summary>
    public static IQueryable<ScoredRequest> WithScores(this IQueryable<SongRequest> requests, QueueDbContext db) =>
        requests.Select(request => new ScoredRequest(
            request, db.Votes.Where(vote => vote.RequestId == request.Id).Sum(vote => vote.Value)));

    /// <summary>Os votos que a comanda deu nos pedidos que esperam nesta noite.</summary>
    public static IQueryable<Vote> VotesInWaiting(this QueueDbContext db, DateOnly night, int comanda)
    {
        var waiting = db.Requests.Waiting(night).Select(request => request.Id);
        return db.Votes.Where(vote => vote.Comanda == comanda && waiting.Contains(vote.RequestId));
    }

    /// <summary>Os começos desta noite que contam para a ordem justa, na ordem em que foram gravados.</summary>
    public static IQueryable<ComandaMoment> FairStarts(this IQueryable<SongRequest> requests, DateOnly night) => requests
        .Where(request => request.StartOrder != null && request.Night == night
            && request.Comanda != null && request.FinishReason != FinishReason.Failed)
        .OrderBy(request => request.StartOrder)
        .Select(request => new ComandaMoment(request.Comanda!.Value, request.StartedAt!.Value));

    public static Task<bool> IsPausedAsync(this QueueDbContext db, DateOnly night, CancellationToken ct) =>
        db.Pauses.AnyAsync(pause => pause.Night == night, ct);

    public static Task<bool> IsBlockedAsync(this QueueDbContext db, DateOnly night, int comanda, CancellationToken ct) =>
        db.Blocks.AnyAsync(block => block.Night == night && block.Comanda == comanda, ct);
}
