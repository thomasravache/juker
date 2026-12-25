using Juker.Infrastructure;

namespace Juker.Modules.Sessions.Features.Leave;

/// <summary>Encerra só a sessão deste código. Devolve se ela existia.</summary>
internal sealed record LeaveCommand(string Token) : ICommand<bool>
{
    /// <summary>Só o nome: o código da sessão não pode ir para o log.</summary>
    public override string ToString() => nameof(LeaveCommand);
}
