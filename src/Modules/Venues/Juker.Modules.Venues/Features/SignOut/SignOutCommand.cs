using Juker.Infrastructure;

namespace Juker.Modules.Venues.Features.SignOut;

/// <summary>Encerra só a sessão deste código. Devolve se ela existia.</summary>
internal sealed record SignOutCommand(string Token) : ICommand<bool>
{
    /// <summary>Só o nome: o código da sessão não pode ir para o log.</summary>
    public override string ToString() => nameof(SignOutCommand);
}
