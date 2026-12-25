using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.ClearQueue;

/// <summary>O bar tira todos os pedidos que esperam. Devolve quantos eram.</summary>
internal sealed record ClearQueueCommand(VenueId Venue) : ICommand<int>;
