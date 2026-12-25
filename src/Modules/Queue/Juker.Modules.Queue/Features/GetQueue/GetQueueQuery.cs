using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.GetQueue;

/// <summary>A que toca, as próximas na ordem justa e se o bar recebe pedidos.</summary>
internal sealed record GetQueueQuery(VenueId Venue) : IQuery<QueueSnapshot>;
