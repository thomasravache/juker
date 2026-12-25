using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.AddRequest;

internal sealed class AddRequestHandler(QueueDbContext db, VenueNight venueNight, ICatalogModule catalog, IIdGenerator ids)
    : ICommandHandler<AddRequestCommand, QueueItem>
{
    private static readonly Error RequestsPaused =
        new("REQUESTS_PAUSED", "O bar pausou os pedidos por enquanto.", ErrorType.Forbidden);

    private static readonly Error ComandaBlocked = new(
        "COMANDA_BLOCKED",
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
        ErrorType.Forbidden);

    private static readonly Error MediaNotFound = new("MEDIA_NOT_FOUND", "Não achamos essa música.", ErrorType.NotFound);

    private static readonly Error MediaUnavailable =
        new("MEDIA_UNAVAILABLE", "Essa música não está disponível agora.", ErrorType.BusinessRule);

    private static readonly Error MediaTooLong =
        new("MEDIA_TOO_LONG", "Essa música passa do limite de duração do bar.", ErrorType.BusinessRule);

    private static readonly Error PlayingNow = new("ALREADY_IN_QUEUE", "Essa música está tocando agora.", ErrorType.Conflict);

    private static readonly Error RequestedByOther =
        new("ALREADY_IN_QUEUE", "Outra comanda já pediu essa música. Ela está na fila.", ErrorType.Conflict);

    private static readonly Error RecentlyPlayed = new(
        "RECENTLY_PLAYED", "Essa música já passou pela TV há pouco. Tente de novo mais tarde.", ErrorType.BusinessRule);

    public async Task<Result<QueueItem>> Handle(AddRequestCommand command, CancellationToken ct)
    {
        // Antes da vez: enquanto o catálogo responde, ninguém espera.
        var guest = command.Guest;
        var media = await catalog.FindAsync(guest.Venue, command.MediaId, ct).ConfigureAwait(false);
        return await venueNight.InTurnAsync(guest.Venue, moment => AddAsync(guest, media, moment, ct), ct).ConfigureAwait(false);
    }

    private static Error ComandaLimit(int waiting) => new(
        "COMANDA_LIMIT_REACHED",
        $"Sua comanda já tem {waiting} {(waiting == 1 ? "música" : "músicas")} esperando. Quando uma tocar, dá para pedir outra. "
            + "Não foi você? Fale com a equipe do bar.",
        ErrorType.BusinessRule);

    private static Error? RefuseMedia(MediaItem media, TimeSpan maxDuration)
    {
        if (!media.Playable)
        {
            return MediaUnavailable;
        }

        return media.Duration > maxDuration ? MediaTooLong : null;
    }

    // Os motivos na ordem da tabela "Pedir" da SPEC-0018: com mais de um, vale o primeiro.
    private async Task<Result<QueueItem>> AddAsync(GuestIdentity guest, MediaItem? media, NightMoment moment, CancellationToken ct)
    {
        if (await RefuseComandaAsync(guest.Comanda, moment.Night, ct).ConfigureAwait(false) is { } comandaRefusal)
        {
            return Result<QueueItem>.Failure(comandaRefusal);
        }

        if (media is null)
        {
            return Result<QueueItem>.Failure(MediaNotFound);
        }

        if (RefuseMedia(media, moment.Rules.MaxVideoDuration) is { } mediaRefusal)
        {
            return Result<QueueItem>.Failure(mediaRefusal);
        }

        var waiting = await db.Requests.AsNoTracking().Waiting(moment.Night).ToListAsync(ct).ConfigureAwait(false);
        var own = waiting.Find(request => request.MediaId == media.MediaId && request.Comanda == guest.Comanda);
        if (own is null)
        {
            var otherWaits = waiting.Exists(request => request.MediaId == media.MediaId);
            if (await RefuseRepeatAsync(media.MediaId, otherWaits, moment, ct).ConfigureAwait(false) is { } repeatRefusal)
            {
                return Result<QueueItem>.Failure(repeatRefusal);
            }

            var pending = waiting.Count(request => request.Comanda == guest.Comanda);
            if (pending >= moment.Rules.MaxPendingPerComanda)
            {
                return Result<QueueItem>.Failure(ComandaLimit(pending));
            }

            own = SongRequest.FromGuest(ids.NewId(), guest, media, moment);
            db.Requests.Add(own);
            waiting.Add(own);
        }

        var starts = await db.Requests.FairStarts(moment.Night).ToListAsync(ct).ConfigureAwait(false);
        return Result<QueueItem>.Success(WaitingLine.ToItems(starts, waiting).Single(item => item.RequestId == own.Id));
    }

    private async Task<Error?> RefuseComandaAsync(int comanda, DateOnly night, CancellationToken ct)
    {
        if (await db.IsPausedAsync(night, ct).ConfigureAwait(false))
        {
            return RequestsPaused;
        }

        return await db.IsBlockedAsync(night, comanda, ct).ConfigureAwait(false) ? ComandaBlocked : null;
    }

    private async Task<Error?> RefuseRepeatAsync(Guid mediaId, bool otherWaits, NightMoment moment, CancellationToken ct)
    {
        if (await db.Requests.Playing().AnyAsync(request => request.MediaId == mediaId, ct).ConfigureAwait(false))
        {
            return PlayingNow;
        }

        if (otherWaits)
        {
            return RequestedByOther;
        }

        // Só o que uma comanda ouviu, de qualquer noite: a janela atravessa a virada.
        var windowStart = moment.Now - moment.Rules.RepeatWindow;
        var heard = await db.Requests
            .Where(request => request.MediaId == mediaId && request.StartOrder != null && request.Comanda != null)
            .Where(request => request.FinishedAt > windowStart && request.FinishReason != FinishReason.Failed)
            .AnyAsync(ct)
            .ConfigureAwait(false);
        return heard ? RecentlyPlayed : null;
    }
}
