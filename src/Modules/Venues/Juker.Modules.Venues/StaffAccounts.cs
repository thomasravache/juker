#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0040): ChangePasswordAsync lança NotImplementedException até a implementação
using Juker.Infrastructure;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Features.FindStaffSession;
using Juker.Modules.Venues.Features.SignIn;
using Juker.Modules.Venues.Features.SignOut;
using Juker.SharedKernel;

namespace Juker.Modules.Venues;

/// <summary>
/// O <see cref="IStaffAccounts"/> das telas e do host. Não define o bar da requisição: quem chama só tem o usuário ou o
/// código da sessão, e é a resposta que diz qual é o bar.
/// </summary>
internal sealed class StaffAccounts(
    ICommandHandler<SignInCommand, StaffSession> signIn,
    IQueryHandler<FindStaffSessionQuery, StaffIdentity?> findSession,
    ICommandHandler<SignOutCommand, bool> signOut) : IStaffAccounts
{
    public Task<Result<StaffSession>> SignInAsync(string userName, string password, string network, CancellationToken cancellationToken) =>
        signIn.Handle(new SignInCommand(userName, password, network), cancellationToken);

    public async Task<StaffIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken) =>
        (await findSession.Handle(new FindStaffSessionQuery(token), cancellationToken).ConfigureAwait(false)).Value;

    public Task SignOutAsync(string token, CancellationToken cancellationToken) =>
        signOut.Handle(new SignOutCommand(token), cancellationToken);

    public Task<Result<string>> ChangePasswordAsync(
        StaffIdentity staff, string current, string keepToken, CancellationToken cancellationToken) => throw new NotImplementedException();
}
