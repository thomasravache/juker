using Juker.Infrastructure;
using Juker.Modules.Playback.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.ConnectTv;

/// <summary>Conecta uma TV nova ao bar, no lugar da anterior.</summary>
internal sealed record ConnectTvCommand(VenueId Venue) : ICommand<TvSession>;
