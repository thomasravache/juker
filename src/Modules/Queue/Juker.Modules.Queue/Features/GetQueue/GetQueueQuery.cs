using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.GetQueue;

/// <summary>A que toca, as próximas na ordem em que vão tocar e se o bar recebe pedidos.</summary>
internal sealed record GetQueueQuery(VenueId Venue) : IQuery<QueueSnapshot>;
