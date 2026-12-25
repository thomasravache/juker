using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Juker.IntegrationTests.Venues;

/// <summary>O <see cref="PasswordHasher{TUser}"/> verdadeiro, que anota cada conferência.</summary>
internal sealed class CountingPasswordHasher<TUser>(PasswordChecks checks, IOptions<PasswordHasherOptions> options) : IPasswordHasher<TUser>
    where TUser : class
{
    private readonly PasswordHasher<TUser> _real = new(options);

    public string HashPassword(TUser user, string password) => _real.HashPassword(user, password);

    public PasswordVerificationResult VerifyHashedPassword(TUser user, string hashedPassword, string providedPassword)
    {
        checks.Add(hashedPassword);
        return _real.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}
