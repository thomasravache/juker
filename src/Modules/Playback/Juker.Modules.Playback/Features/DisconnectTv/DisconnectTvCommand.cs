using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.DisconnectTv;

/// <summary>A TV do bar deixa de valer. Devolve se havia uma.</summary>
internal sealed record DisconnectTvCommand(VenueId Venue) : ICommand<bool>;
