using Juker.Infrastructure;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Sessions.Features.Enter;

/// <summary>Entrar com uma comanda e o código ou o passe da TV, como foram digitados.</summary>
internal sealed record EnterCommand(EntryAttempt Attempt) : ICommand<GuestSession>
{
    /// <summary>Só o nome: a tentativa leva o passe e a chave de rede, que não podem ir para o log.</summary>
    public override string ToString() => nameof(EnterCommand);
}
