using Juker.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.SetBanned;

internal sealed class SetBannedHandler(CatalogDbContext db) : ICommandHandler<SetBannedCommand, bool>
{
    public async Task<Result<bool>> Handle(SetBannedCommand command, CancellationToken ct)
    {
        var changed = command.Banned
            ? await db.BanAsync(command.Venue, command.MediaId, ct).ConfigureAwait(false)
            : await db.MediaBans.Where(ban => ban.MediaId == command.MediaId).ExecuteDeleteAsync(ct).ConfigureAwait(false);
        return Result<bool>.Success(changed > 0);
    }
}
