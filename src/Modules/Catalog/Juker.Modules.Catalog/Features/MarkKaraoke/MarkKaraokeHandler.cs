using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.MarkKaraoke;

internal sealed class MarkKaraokeHandler(CatalogDbContext db, IVenuesModule venues, TimeProvider time) : ICommandHandler<MarkKaraokeCommand, bool>
{
    public async Task<Result<bool>> Handle(MarkKaraokeCommand command, CancellationToken ct)
    {
        var guest = command.Guest;
        var rules = await venues.GetRulesAsync(guest.Venue, ct).ConfigureAwait(false);
        if (guest.Night != rules.NightOf(time.GetUtcNow()))
        {
            return Result<bool>.Success(false);
        }

        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            // Na vez da importação: ela lê a música antes de gravar, e a marca posta no meio ficaria numa música já importada.
            await db.WaitForOtherImportsAsync(ct).ConfigureAwait(false);
            var found = db.ExternalSearches.Of(guest).Where(search => search.Karaoke);
            var changed = await db.Media
                .Where(media => media.Id == command.MediaId && media.IsExternal && media.Kind == MediaKind.Other)
                .Where(media => found.Any(search => search.MediaIds!.Contains(media.Id)))
                .ExecuteUpdateAsync(media => media.SetProperty(marked => marked.Kind, MediaKind.Karaoke), ct)
                .ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return Result<bool>.Success(changed > 0);
        }
    }
}
