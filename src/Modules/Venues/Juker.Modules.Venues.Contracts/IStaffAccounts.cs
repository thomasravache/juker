using Juker.SharedKernel;

namespace Juker.Modules.Venues.Contracts;

/// <summary>Contas e sessões da equipe do bar.</summary>
public interface IStaffAccounts
{
    /// <param name="network">Chave de rede de quem tenta (só para o limite de tentativas; não é gravada).</param>
    Task<Result<StaffSession>> SignInAsync(string userName, string password, string network, CancellationToken cancellationToken);

    /// <summary>De quem é a sessão, ou null se o código não existe, venceu ou foi encerrado.</summary>
    Task<StaffIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken);

    Task SignOutAsync(string token, CancellationToken cancellationToken);
}
