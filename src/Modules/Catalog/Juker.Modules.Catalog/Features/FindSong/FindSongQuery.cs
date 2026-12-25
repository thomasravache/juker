using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Features.FindSong;

/// <summary>A música com este ID, mesmo que não toque no bar da requisição.</summary>
internal sealed record FindSongQuery(Guid MediaId) : IQuery<MediaItem?>;
