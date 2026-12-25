using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.BlockComanda;

/// <summary>Bloqueia a comanda nesta noite, tira os pedidos dela e pula a que toca, se for dela. Devolve quantos acabaram.</summary>
internal sealed record BlockComandaCommand(VenueId Venue, int Comanda) : ICommand<int>;
