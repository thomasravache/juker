using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.SearchSongs;

/// <summary>As músicas que tocam no bar e que o texto acha.</summary>
/// <param name="Text">O texto como foi digitado.</param>
internal sealed record SearchSongsQuery(VenueId Venue, string Text, bool KaraokeOnly) : IQuery<IReadOnlyList<MediaItem>>;
