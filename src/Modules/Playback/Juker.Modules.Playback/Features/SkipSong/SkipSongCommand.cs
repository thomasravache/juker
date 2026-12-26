using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Playback.Features.SkipSong;

/// <summary>Pula a que toca, se for esta. Devolve se era.</summary>
internal sealed record SkipSongCommand(VenueId Venue, Guid RequestId) : ICommand<bool>;
