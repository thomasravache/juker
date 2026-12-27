using System.Collections.Concurrent;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

/// <summary>Contas e sessões da equipe em memória, sem limite de tentativas.</summary>
public sealed class FakeStaffAccounts(TimeProvider time) : IStaffAccounts
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);

    private readonly ConcurrentDictionary<string, (StaffIdentity Staff, string Password)> _accounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, StaffSession> _sessions = new(StringComparer.Ordinal);

    /// <summary>Acrescenta uma pessoa da equipe, que entra com este usuário e esta senha.</summary>
    public void Add(StaffIdentity staff, string userName, string password) => _accounts[userName] = (staff, password);

    public Task<Result<StaffSession>> SignInAsync(string userName, string password, string network, CancellationToken cancellationToken)
    {
        if (!_accounts.TryGetValue(userName, out var account) || !string.Equals(account.Password, password, StringComparison.Ordinal))
        {
            return Task.FromResult(Result<StaffSession>.Failure(
                new Error("INVALID_CREDENTIALS", "Usuário ou senha inválidos.", ErrorType.Unauthorized)));
        }

        var session = new StaffSession(account.Staff, Guid.NewGuid().ToString("N"), time.GetUtcNow() + SessionLifetime);
        _sessions[session.Token] = session;
        return Task.FromResult(Result<StaffSession>.Success(session));
    }

    public Task<StaffIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken) =>
        Task.FromResult(_sessions.TryGetValue(token, out var session) && time.GetUtcNow() < session.ExpiresAt ? session.Staff : null);

    public Task SignOutAsync(string token, CancellationToken cancellationToken)
    {
        _sessions.TryRemove(token, out _);
        return Task.CompletedTask;
    }

    public Task<Result<string>> ChangePasswordAsync(
        StaffIdentity staff, string current, string keepToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(staff);
        var (userName, account) = _accounts.FirstOrDefault(entry => entry.Value.Staff.StaffId == staff.StaffId);
        if (userName is null || !string.Equals(account.Password, current, StringComparison.Ordinal))
        {
            return Task.FromResult(Result<string>.Failure(
                new Error("PASSWORD_WRONG", "A senha atual não confere.", ErrorType.Unauthorized)));
        }

        var password = Guid.NewGuid().ToString("N");
        _accounts[userName] = account with { Password = password };
        foreach (var session in _sessions.Values.Where(session => session.Staff.StaffId == staff.StaffId))
        {
            if (!string.Equals(session.Token, keepToken, StringComparison.Ordinal))
            {
                _sessions.TryRemove(session.Token, out _);
            }
        }

        return Task.FromResult(Result<string>.Success(password));
    }
}
