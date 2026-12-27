using Juker.Infrastructure;
using Juker.Modules.Sessions.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Sessions.Features.CountComandas;

internal sealed class CountComandasHandler(SessionsDbContext db) : IQueryHandler<CountComandasQuery, int>
{
    // A sessão que acabou também conta: a linha da entrada fica.
    public async Task<Result<int>> Handle(CountComandasQuery query, CancellationToken ct) => Result<int>.Success(await db.Entries
        .Where(entry => entry.Night == query.Night)
        .Select(entry => entry.Comanda)
        .Distinct()
        .CountAsync(ct)
        .ConfigureAwait(false));
}
