using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.SetPaused;

/// <summary>Pausa ou continua. Devolve como ficou.</summary>
internal sealed record SetPausedCommand(VenueId Venue, bool Paused) : ICommand<bool>;
