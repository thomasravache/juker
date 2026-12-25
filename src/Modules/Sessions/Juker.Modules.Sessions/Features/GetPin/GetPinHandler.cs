using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Sessions.Domain;
using Juker.Modules.Sessions.Infrastructure.Persistence;
using Juker.SharedKernel;

namespace Juker.Modules.Sessions.Features.GetPin;

internal sealed class GetPinHandler(VenueSecrets secrets, TimeProvider time) : IQueryHandler<GetPinQuery, VenuePin>
{
    public async Task<Result<VenuePin>> Handle(GetPinQuery query, CancellationToken ct)
    {
        var secret = await secrets.GetAsync(query.Venue, ct).ConfigureAwait(false);
        return Result<VenuePin>.Success(TvPin.At(secret, time.GetUtcNow()));
    }
}
