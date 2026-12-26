using Juker.Infrastructure;
using Juker.Modules.Playback.Infrastructure;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Net.Codecrete.QrCodeGenerator;

namespace Juker.Modules.Playback.Features.GetQrCode;

internal sealed class GetQrCodeHandler(IVenuesModule venues, ISessionsModule sessions) : IQueryHandler<GetQrCodeQuery, string>
{
    private const int MarginModules = 4;

    public async Task<Result<string>> Handle(GetQrCodeQuery query, CancellationToken ct)
    {
        var page = new VenuePage(query.Site, await venues.GetAsync(query.Venue, ct).ConfigureAwait(false));
        var pin = await sessions.GetPinAsync(query.Venue, ct).ConfigureAwait(false);
        return Result<string>.Success(QrCode.EncodeText(page.QrText(pin), QrCode.Ecc.Medium).ToSvgString(MarginModules));
    }
}
