using Juker.Infrastructure;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features.ForgetComanda;

/// <summary>Apaga os pedidos, os votos e o bloqueio da comanda numa noite. Devolve quantos pedidos apagou.</summary>
internal sealed record ForgetComandaCommand(VenueId Venue, DateOnly Night, int Comanda) : ICommand<int>;
