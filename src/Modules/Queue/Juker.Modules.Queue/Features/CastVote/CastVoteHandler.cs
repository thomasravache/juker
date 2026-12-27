using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Juker.Modules.Queue.Features.CastVote;

internal sealed class CastVoteHandler(QueueDbContext db, VenueNight venueNight, ILogger<CastVoteHandler> logger)
    : ICommandHandler<CastVoteCommand, int?>
{
    private static readonly Error ValueInvalid = new("VOTE_VALUE_INVALID", "Voto inválido.", ErrorType.Validation);

    private static readonly Error OwnRequest = new("VOTE_OWN", "Não dá para votar na música da sua comanda.", ErrorType.Forbidden);

    // Sem dizer quem votou: isso só a equipe vê, no painel.
    private static readonly Action<ILogger, Guid, Guid, int, Exception?> LogVotedOut = LoggerMessage.Define<Guid, Guid, int>(
        LogLevel.Information,
        new EventId(1, nameof(LogVotedOut)),
        "Bar {VenueId}: o pedido {RequestId} saiu da fila pelos votos, com saldo {Score}");

    public async Task<Result<int?>> Handle(CastVoteCommand command, CancellationToken ct)
    {
        if (command.Value is < -1 or > 1)
        {
            return Result<int?>.Failure(ValueInvalid);
        }

        var venue = command.Guest.Venue;
        var voted = await venueNight.InTurnAsync(venue, moment => VoteAsync(command, moment, ct), ct).ConfigureAwait(false);
        if (voted.IsSuccess && voted.Value is { } score)
        {
            LogVotedOut(logger, venue.Value, command.RequestId, score, null);
        }

        return voted;
    }

    // Os motivos na ordem da tabela "Votar" da SPEC-0019: com mais de um, vale o primeiro.
    private async Task<Result<int?>> VoteAsync(CastVoteCommand command, NightMoment moment, CancellationToken ct)
    {
        var comanda = command.Guest.Comanda;
        if (await db.IsBlockedAsync(moment.Night, comanda, ct).ConfigureAwait(false))
        {
            return Result<int?>.Failure(ComandaErrors.Blocked);
        }

        var request = await db.Requests.SingleOrDefaultAsync(saved => saved.Id == command.RequestId, ct).ConfigureAwait(false);
        if (request is null)
        {
            return Result<int?>.Failure(RequestErrors.RequestNotFound);
        }

        if (request.Comanda == comanda)
        {
            return Result<int?>.Failure(OwnRequest);
        }

        if (!request.IsWaiting(moment.Night))
        {
            return Result<int?>.Failure(RequestErrors.NotWaiting);
        }

        var votes = await db.Votes.Where(vote => vote.RequestId == request.Id).ToListAsync(ct).ConfigureAwait(false);
        var own = votes.Find(vote => vote.Comanda == comanda);
        var previous = own?.Value ?? 0;
        var score = votes.Sum(vote => vote.Value) - previous + command.Value;
        switch (own, command.Value)
        {
            case (null, not 0):
                db.Votes.Add(new Vote(request, comanda, command.Value));
                break;
            case (not null, 0):
                db.Votes.Remove(own);
                break;
            case (not null, _):
                own.ChangeTo(command.Value);
                break;
        }

        if (!Vote.TakesOut(previous, command.Value, score, moment.Rules.VotesToRemove))
        {
            return Result<int?>.Success(null);
        }

        request.Finish(FinishReason.VotedOut, moment);
        return Result<int?>.Success(score);
    }
}
