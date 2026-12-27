using Juker.Infrastructure;

namespace Juker.Modules.Sessions.Features.ForgetComanda;

/// <summary>Apaga as entradas da comanda numa noite e devolve quantas. O bar é o da requisição.</summary>
internal sealed record ForgetComandaCommand(DateOnly Night, int Comanda) : ICommand<int>;
