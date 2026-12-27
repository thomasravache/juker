using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Features.ListBanned;

/// <summary>As músicas vetadas no bar da requisição, em ordem de título.</summary>
internal sealed record ListBannedQuery : IQuery<IReadOnlyList<MediaItem>>;
