using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.GetQrCode;

/// <summary>O desenho, em SVG, do QR que leva à página do bar com o passe de agora.</summary>
/// <param name="Venue">O bar.</param>
/// <param name="Site">O endereço do site, sem barra no fim.</param>
internal sealed record GetQrCodeQuery(VenueId Venue, string Site) : IQuery<string>;
