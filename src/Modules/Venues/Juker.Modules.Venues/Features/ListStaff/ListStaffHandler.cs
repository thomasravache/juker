using Juker.Infrastructure;
using Juker.Modules.Venues.Cli;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Venues.Features.ListStaff;

internal sealed class ListStaffHandler(VenuesDbContext db) : IQueryHandler<ListStaffQuery, IReadOnlyList<StaffLine>>
{
    public async Task<Result<IReadOnlyList<StaffLine>>> Handle(ListStaffQuery query, CancellationToken ct)
    {
        var staff = await db.Staff
            .Select(person => new StaffLine(person.UserName, person.Name))
            .ToListAsync(ct)
            .ConfigureAwait(false);

        // Aqui, e não no banco, onde a ordem do ponto e do hífen depende do idioma da instalação.
        return Result<IReadOnlyList<StaffLine>>.Success([.. staff.OrderBy(person => person.UserName, StringComparer.Ordinal)]);
    }
}
