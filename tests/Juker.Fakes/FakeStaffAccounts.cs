using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Contas e sessões da equipe em memória.</summary>
public sealed class FakeStaffAccounts : IStaffAccounts
{
    /// <summary>Acrescenta uma pessoa da equipe, que entra com este usuário e esta senha.</summary>
    public void Add(StaffIdentity staff, string userName, string password) => throw new NotImplementedException();

    public Task<Result<StaffSession>> SignInAsync(string userName, string password, string network, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<StaffIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task SignOutAsync(string token, CancellationToken cancellationToken) => throw new NotImplementedException();
}
