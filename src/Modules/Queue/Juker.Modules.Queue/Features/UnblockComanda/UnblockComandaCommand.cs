using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.UnblockComanda;

/// <summary>Devolve à comanda o direito de pedir nesta noite. Devolve se ela estava bloqueada.</summary>
internal sealed record UnblockComandaCommand(VenueId Venue, int Comanda) : ICommand<bool>;
