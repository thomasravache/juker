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
            ? await BanAsync(command, ct).ConfigureAwait(false)
            : await db.MediaBans.Where(ban => ban.MediaId == command.MediaId).ExecuteDeleteAsync(ct).ConfigureAwait(false);
        return Result<bool>.Success(changed > 0);
    }

    // Na vez da limpeza diária: sem ela, a música podia ser apagada com o veto que acabou de entrar.
    private async Task<int> BanAsync(SetBannedCommand command, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.WaitForOtherImportsAsync(ct).ConfigureAwait(false);
            var changed = await db.BanAsync(command.Venue, command.MediaId, ct).ConfigureAwait(false);
            await transaction.CommitAsync(ct).ConfigureAwait(false);
            return changed;
        }
    }
}
