using System.Collections.Concurrent;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>O módulo de verdade, com cada tentativa de entrar anotada.</summary>
internal sealed class ObservedStaffAccounts(IStaffAccounts inner, ConcurrentQueue<SignInAttempt> attempts) : IStaffAccounts
{
    public async Task<Result<StaffSession>> SignInAsync(string userName, string password, string network, CancellationToken cancellationToken)
    {
        var result = await inner.SignInAsync(userName, password, network, cancellationToken);
        attempts.Enqueue(new SignInAttempt(network, result.IsFailure ? null : result.Value.Token));
        return result;
    }

    public Task<StaffIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken) => inner.FindSessionAsync(token, cancellationToken);

    public Task SignOutAsync(string token, CancellationToken cancellationToken) => inner.SignOutAsync(token, cancellationToken);

    public Task<Result<string>> ChangePasswordAsync(
        StaffIdentity staff, string current, string keepToken, CancellationToken cancellationToken) =>
        inner.ChangePasswordAsync(staff, current, keepToken, cancellationToken);
}
