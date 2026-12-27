using Juker.Infrastructure;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Features.SetExternalEnabled;

internal sealed class SetExternalEnabledHandler(CatalogDbContext db) : ICommandHandler<SetExternalEnabledCommand, bool>
{
    public async Task<Result<bool>> Handle(SetExternalEnabledCommand command, CancellationToken ct)
    {
        var changed = command.Enabled
            ? await db.ExternalRefusals.ExecuteDeleteAsync(ct).ConfigureAwait(false)
            : await db.RefuseExternalsAsync(command.Venue, ct).ConfigureAwait(false);
        return Result<bool>.Success(changed > 0);
    }
}
