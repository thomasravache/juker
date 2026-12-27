using Juker.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.MarkUnplayable;

internal sealed class MarkUnplayableHandler(CatalogDbContext db) : ICommandHandler<MarkUnplayableCommand, bool>
{
    public async Task<Result<bool>> Handle(MarkUnplayableCommand command, CancellationToken ct)
    {
        var changed = await db.Media
            .Where(media => media.Id == command.MediaId && media.Available)
            .ExecuteUpdateAsync(
                media => media
                    .SetProperty(marked => marked.Available, false)
                    .SetProperty(marked => marked.TvFailures, marked => marked.TvFailures + 1),
                ct)
            .ConfigureAwait(false);
        return Result<bool>.Success(changed > 0);
    }
}
