using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.AddByLink;

internal sealed class AddByLinkHandler(
    ExternalSwitch externals,
    IComandaBlocks blocks,
    IVenuesModule venues,
    ExternalVideos known,
    LinkLedger ledger,
    IVideoLookup videos) : ICommandHandler<AddByLinkCommand, MediaItem>
{
    // Na ordem da SPEC-0046, seção 6: com mais de um motivo, vale o primeiro.
    public async Task<Result<MediaItem>> Handle(AddByLinkCommand command, CancellationToken ct)
    {
        var guest = command.Guest;
        if (!await externals.IsEnabledAsync(guest.Venue, ct).ConfigureAwait(false))
        {
            return Result<MediaItem>.Failure(ExternalErrors.Off);
        }

        if (await blocks.IsBlockedAsync(guest.Venue, guest.Comanda, ct).ConfigureAwait(false))
        {
            return Result<MediaItem>.Failure(ExternalErrors.ComandaBlocked);
        }

        if (videos.ReadId(command.Link) is not { } code)
        {
            return Result<MediaItem>.Failure(LinkErrors.Invalid);
        }

        var song = await known.FindKnownAsync(code, ct).ConfigureAwait(false);
        if (song is null)
        {
            if (await ledger.ReserveAsync(guest, ct).ConfigureAwait(false) is not { } pastedId)
            {
                return Result<MediaItem>.Failure(LinkErrors.LimitReached);
            }

            if (!await AskAsync(code, pastedId).ConfigureAwait(false))
            {
                return Result<MediaItem>.Failure(LinkErrors.Unavailable);
            }

            song = await known.FindKnownAsync(code, ct).ConfigureAwait(false);
        }

        var rules = await venues.GetRulesAsync(guest.Venue, ct).ConfigureAwait(false);
        if (song is not { Item.Playable: true } || !RequestRule.Allows(song, rules))
        {
            return Result<MediaItem>.Failure(LinkErrors.MediaUnavailable);
        }

        return song.Item.Duration <= rules.MaxVideoDuration
            ? Result<MediaItem>.Success(song.Item.WithThumbnail())
            : Result<MediaItem>.Failure(LinkErrors.MediaTooLong);
    }

    /// <summary>Faz a consulta da vaga reservada. Falso se ela falhou, e aí a vaga já voltou.</summary>
    /// <remarks>Sem o token da requisição: quem fecha a página no meio deixa o vídeo guardado.</remarks>
    private async Task<bool> AskAsync(string code, Guid pastedId)
    {
        var isAnswered = false;
        try
        {
            var found = await videos.FindAsync(code, CancellationToken.None).ConfigureAwait(false);
            if (found.IsSuccess)
            {
                var allowed = found.Value is { } video && ExternalFilter.Allows(video) ? video : null;
                await ledger.AnswerAsync(pastedId, allowed, CancellationToken.None).ConfigureAwait(false);
                isAnswered = true;
            }

            return isAnswered;
        }
        finally
        {
            if (!isAnswered)
            {
                await ledger.ReleaseAsync(pastedId, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }
}
