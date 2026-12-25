using Juker.Infrastructure;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.FinishCurrent;

/// <summary>Encerra a que toca, se for esta. Devolve se era.</summary>
internal sealed record FinishCurrentCommand(VenueId Venue, Guid RequestId, FinishReason Reason) : ICommand<bool>;
