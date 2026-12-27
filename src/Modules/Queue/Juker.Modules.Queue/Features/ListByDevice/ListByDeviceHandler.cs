using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Domain;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Queue.Features.ListByDevice;

internal sealed class ListByDeviceHandler(QueueDbContext db, TimeProvider time)
    : IQueryHandler<ListByDeviceQuery, IReadOnlyList<MediaItem>>
{
    public async Task<Result<IReadOnlyList<MediaItem>>> Handle(ListByDeviceQuery query, CancellationToken ct)
    {
        // A limpeza roda uma vez por dia: até lá, o pedido vencido ainda está no banco.
        var oldest = time.GetUtcNow() - SongRequest.Retention;
        var own = db.Requests
            .AsNoTracking()
            .Where(request => request.DeviceId == query.Guest.DeviceId && request.RequestedAt >= oldest);

        // De cada música, só o pedido mais novo.
        var songs = await own
            .Where(request => !own.Any(newer => newer.MediaId == request.MediaId && newer.Sequence > request.Sequence))
            .OrderByDescending(request => request.Sequence)
            .Take(query.Limit)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return Result<IReadOnlyList<MediaItem>>.Success([.. songs.Select(request => request.ToMedia())]);
    }
}
