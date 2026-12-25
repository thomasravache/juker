using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.FindComandaBlock;

/// <summary>Se a comanda está bloqueada nesta noite.</summary>
internal sealed record FindComandaBlockQuery(VenueId Venue, int Comanda) : IQuery<bool>;
