using Juker.Infrastructure;
using Juker.Modules.Playback.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.GetStatus;

/// <summary>A situação da TV do bar agora.</summary>
internal sealed record GetStatusQuery(VenueId Venue) : IQuery<PlayerStatus>;
