using Juker.SharedKernel;

namespace Juker.Modules.Queue.Features;

/// <summary>O que a comanda bloqueada ouve ao pedir e ao votar.</summary>
internal static class ComandaErrors
{
    public static readonly Error Blocked = new(
        "COMANDA_BLOCKED",
        "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
        ErrorType.Forbidden);
}
