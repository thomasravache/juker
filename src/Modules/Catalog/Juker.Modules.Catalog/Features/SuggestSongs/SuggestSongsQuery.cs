using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.SuggestSongs;

/// <summary>As primeiras da playlist da casa que o cliente do bar pode pedir, na ordem dela.</summary>
internal sealed record SuggestSongsQuery(VenueId Venue, bool KaraokeOnly) : IQuery<IReadOnlyList<MediaItem>>;
