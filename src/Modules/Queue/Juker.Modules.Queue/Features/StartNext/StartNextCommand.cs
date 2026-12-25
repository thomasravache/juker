using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.StartNext;

/// <summary>Começa a próxima, se nada toca. Devolve a que está tocando; nulo se não há o que tocar.</summary>
internal sealed record StartNextCommand(VenueId Venue, bool HouseFirst) : ICommand<QueueItem?>;
