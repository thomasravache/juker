using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.ListComandaBlocks;

/// <summary>As comandas bloqueadas nesta noite, em ordem crescente.</summary>
internal sealed record ListComandaBlocksQuery(VenueId Venue) : IQuery<IReadOnlyList<int>>;
