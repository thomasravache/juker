using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Features.SearchSongs;

/// <summary>As músicas que o cliente do bar pode pedir e que o texto acha.</summary>
/// <param name="Text">O texto como foi digitado.</param>
/// <param name="CountMiss">Se a busca sem resultado vai para o log e para a conta.</param>
internal sealed record SearchSongsQuery(VenueId Venue, string Text, bool KaraokeOnly, bool CountMiss)
    : IQuery<IReadOnlyList<MediaItem>>;
