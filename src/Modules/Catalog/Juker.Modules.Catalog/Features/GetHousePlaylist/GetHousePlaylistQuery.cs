using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Features.GetHousePlaylist;

/// <summary>A playlist da casa do bar da requisição, na ordem dela, só com o que toca lá.</summary>
internal sealed record GetHousePlaylistQuery : IQuery<IReadOnlyList<MediaItem>>;
