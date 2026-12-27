using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;

namespace Juker.Modules.Venues.Features.SignIn;

/// <summary>Entrar no painel, com o usuário e a senha como foram digitados.</summary>
internal sealed record SignInCommand(string UserName, string Password, string Network) : ICommand<StaffSession>
{
    /// <summary>Só o nome: a senha e a chave de rede não podem ir para o log.</summary>
    public override string ToString() => nameof(SignInCommand);
}
