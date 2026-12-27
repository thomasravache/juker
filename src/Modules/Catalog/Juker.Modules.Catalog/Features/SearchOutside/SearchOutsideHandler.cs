using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Domain;
using Juker.Modules.Catalog.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.SearchOutside;

internal sealed class SearchOutsideHandler(
    ExternalSwitch externals,
    IComandaBlocks blocks,
    IVenuesModule venues,
    SearchLedger ledger,
    IVideoSearch videos,
    ExternalResultsReader reader) : ICommandHandler<SearchOutsideCommand, ExternalResults>
{
    // Na ordem da SPEC-0014, seção 6: com mais de um motivo, vale o primeiro.
    public async Task<Result<ExternalResults>> Handle(SearchOutsideCommand command, CancellationToken ct)
    {
        var guest = command.Guest;
        if (!await externals.IsEnabledAsync(guest.Venue, ct).ConfigureAwait(false))
        {
            return Result<ExternalResults>.Failure(ExternalErrors.Off);
        }

        if (await blocks.IsBlockedAsync(guest.Venue, guest.Comanda, ct).ConfigureAwait(false))
        {
            return Result<ExternalResults>.Failure(ExternalErrors.ComandaBlocked);
        }

        // O Postgres não guarda o caractere nulo.
        var text = SongSearch.Trim(command.Text.Replace('\0', ' '));
        var key = command.Karaoke ? KaraokeText.ModeKeyOf(text) : SongSearch.KeyOf(text);
        var rules = await venues.GetRulesAsync(guest.Venue, ct).ConfigureAwait(false);
        if (key.Length == 0)
        {
            var left = await reader.CountLeftAsync(guest, rules, ct).ConfigureAwait(false);
            return Result<ExternalResults>.Success(new ExternalResults(Guid.Empty, text, [], left, command.Karaoke));
        }

        var slot = await ledger.ReserveAsync(guest, text, key, command.Karaoke, rules.ExternalSearchesPerComanda, ct).ConfigureAwait(false);
        if (slot.Search is not { } search)
        {
            return Result<ExternalResults>.Failure(slot.Verdict == SearchVerdict.ComandaLimitReached
                ? ExternalErrors.LimitReached(rules.ExternalSearchesPerComanda)
                : ExternalErrors.Unavailable);
        }

        if (slot.Sent is { } sent && !await AskAsync(search, sent).ConfigureAwait(false))
        {
            return Result<ExternalResults>.Failure(ExternalErrors.Unavailable);
        }

        return Result<ExternalResults>.Success(await reader.ReadAsync(search, guest, rules, ct).ConfigureAwait(false));
    }

    /// <summary>Faz a chamada da vaga reservada. Falso se ela falhou, e aí a vaga da comanda já voltou.</summary>
    /// <remarks>Sem o token da requisição: a cota já foi gasta, e quem fecha a página no meio deixa o resultado guardado.</remarks>
    private async Task<bool> AskAsync(ExternalSearch search, SentSearch sent)
    {
        var isAnswered = false;
        try
        {
            var text = search.Karaoke ? KaraokeText.Of(search.Text) : search.Text;
            var answer = await videos.SearchAsync(text, ReserveRetryAsync, CancellationToken.None).ConfigureAwait(false);
            if (answer.QuotaEnded)
            {
                await ledger.CloseDayAsync(sent, CancellationToken.None).ConfigureAwait(false);
            }

            if (answer.Videos is { } found)
            {
                await ledger.AnswerAsync(search, [.. found.Where(ExternalFilter.Allows)], CancellationToken.None).ConfigureAwait(false);
                isAnswered = true;
            }

            return isAnswered;
        }
        finally
        {
            if (!isAnswered)
            {
                await ledger.ReleaseAsync(search, CancellationToken.None).ConfigureAwait(false);
            }
        }

        async Task<bool> ReserveRetryAsync()
        {
            if (await ledger.ReserveRetryAsync(search.VenueId, CancellationToken.None).ConfigureAwait(false) is not { } retry)
            {
                return false;
            }

            sent = retry;
            return true;
        }
    }
}
