using Juker.Infrastructure;
using Juker.Modules.Sessions.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Sessions.Features.ForgetComanda;

internal sealed class ForgetComandaHandler(SessionsDbContext db) : ICommandHandler<ForgetComandaCommand, int>
{
    public async Task<Result<int>> Handle(ForgetComandaCommand command, CancellationToken ct) => Result<int>.Success(await db.Entries
        .Where(entry => entry.Night == command.Night && entry.Comanda == command.Comanda)
        .ExecuteDeleteAsync(ct)
        .ConfigureAwait(false));
}
