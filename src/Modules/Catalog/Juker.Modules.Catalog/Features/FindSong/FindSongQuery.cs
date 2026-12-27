using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.FindSong;

/// <summary>A música com este ID, mesmo que não toque neste bar.</summary>
internal sealed record FindSongQuery(VenueId Venue, Guid MediaId) : IQuery<MediaItem?>;
